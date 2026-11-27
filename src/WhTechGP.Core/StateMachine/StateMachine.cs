namespace WhTechGP.Core.StateMachine;

/// <summary>
/// 轻量状态机（线程安全）。用于 WCS 任务流转（创建→下发→执行→完成/异常）、
/// 设备状态（离线/在线/运行/故障）、单据状态（草稿→已审核→已关闭）等。
/// <para>
/// 相比把状态判断散落在 if/else 中，状态机把「哪些流转合法」集中声明，
/// 非法流转直接拒绝并给出原因，是长期运行系统避免脏数据的关键。
/// </para>
/// </summary>
public interface IStateMachine<TState, TTrigger>
    where TState : struct, Enum
    where TTrigger : struct, Enum
{
    /// <summary>当前状态。</summary>
    TState State { get; }

    /// <summary>该触发器当前是否允许触发。</summary>
    bool CanFire(TTrigger trigger);

    /// <summary>当前状态允许的全部触发器。</summary>
    IReadOnlyList<TTrigger> PermittedTriggers { get; }

    /// <summary>
    /// 触发状态流转。
    /// </summary>
    /// <returns>流转是否成功（被守卫拒绝或配置缺失时返回 false）。</returns>
    Task<bool> FireAsync(TTrigger trigger, object? context = null);

    /// <summary>同步触发（动作中会等待内部异步动作完成）。</summary>
    bool Fire(TTrigger trigger, object? context = null);

    /// <summary>强制重置到指定状态（不执行迁移动作，用于数据修复/初始化）。</summary>
    void Reset(TState state);

    /// <summary>状态流转事件（审计/日志/UI 刷新用）。</summary>
    event EventHandler<StateTransition<TState, TTrigger>>? Transitioned;
}

/// <summary>一次状态流转记录。</summary>
public sealed record StateTransition<TState, TTrigger>(TState From, TState To, TTrigger Trigger, object? Context)
    where TState : struct, Enum
    where TTrigger : struct, Enum;

/// <summary>状态机配置项。</summary>
public sealed class StateConfiguration<TState, TTrigger>
    where TState : struct, Enum
    where TTrigger : struct, Enum
{
    internal TState State { get; }
    internal Dictionary<TTrigger, List<TransitionRule<TState, TTrigger>>> Rules { get; } = new();
    internal Func<object?, Task>? OnEntryAsync { get; private set; }
    internal Func<object?, Task>? OnExitAsync { get; private set; }

    internal StateConfiguration(TState state) => State = state;

    /// <summary>允许 trigger 流转到 target。</summary>
    public StateConfiguration<TState, TTrigger> Permit(TTrigger trigger, TState target)
        => PermitIf(trigger, target, _ => true);

    /// <summary>带守卫条件的流转（守卫不通过则该流转不可用）。</summary>
    public StateConfiguration<TState, TTrigger> PermitIf(TTrigger trigger, TState target, Func<object?, bool> guard)
    {
        if (!Rules.TryGetValue(trigger, out var list))
            Rules[trigger] = list = new List<TransitionRule<TState, TTrigger>>();

        list.Add(new TransitionRule<TState, TTrigger>(target, guard));
        return this;
    }

    /// <summary>忽略该触发器（合法但不改变状态）。</summary>
    public StateConfiguration<TState, TTrigger> Ignore(TTrigger trigger)
        => PermitIf(trigger, State, _ => true);

    /// <summary>进入该状态时执行。</summary>
    public StateConfiguration<TState, TTrigger> OnEntry(Action<object?> action)
    {
        OnEntryAsync = ctx =>
        {
            action(ctx);
            return Task.CompletedTask;
        };
        return this;
    }

    public StateConfiguration<TState, TTrigger> OnEntry(Func<object?, Task> action)
    {
        OnEntryAsync = action;
        return this;
    }

    /// <summary>离开该状态时执行（异步版本）。</summary>
    public StateConfiguration<TState, TTrigger> OnExit(Func<object?, Task> action)
    {
        OnExitAsync = action;
        return this;
    }
}

internal sealed record TransitionRule<TState, TTrigger>(TState Target, Func<object?, bool> Guard)
    where TState : struct, Enum
    where TTrigger : struct, Enum;

/// <summary>状态机默认实现。</summary>
public sealed class StateMachine<TState, TTrigger> : IStateMachine<TState, TTrigger>
    where TState : struct, Enum
    where TTrigger : struct, Enum
{
    private readonly Dictionary<TState, StateConfiguration<TState, TTrigger>> _configurations = new();
    private readonly object _sync = new();
    private TState _state;

    public StateMachine(TState initialState) => _state = initialState;

    public TState State
    {
        get
        {
            lock (_sync) return _state;
        }
    }

    public event EventHandler<StateTransition<TState, TTrigger>>? Transitioned;

    public StateConfiguration<TState, TTrigger> Configure(TState state)
    {
        lock (_sync)
        {
            if (!_configurations.TryGetValue(state, out var config))
                _configurations[state] = config = new StateConfiguration<TState, TTrigger>(state);

            return config;
        }
    }

    public IReadOnlyList<TTrigger> PermittedTriggers
    {
        get
        {
            lock (_sync)
            {
                if (!_configurations.TryGetValue(_state, out var config))
                    return Array.Empty<TTrigger>();

                return config.Rules
                    .Where(kv => kv.Value.Any(r => SafeGuard(r.Guard, null)))
                    .Select(kv => kv.Key)
                    .ToList();
            }
        }
    }

    public bool CanFire(TTrigger trigger) => FindRule(trigger, null) is not null;

    public bool Fire(TTrigger trigger, object? context = null)
        // 同步触发。用 Task.Run 把 FireAsync 调度到线程池再同步等待：
        // 若 OnEntry/OnExit 动作内部 await 后回到捕获的 UI SynchronizationContext，
        // 直接在 UI 线程 GetResult() 会死锁；线程池线程无 UI 上下文，可安全完成。
        => Task.Run(() => FireAsync(trigger, context)).GetAwaiter().GetResult();

    public async Task<bool> FireAsync(TTrigger trigger, object? context = null)
    {
        StateConfiguration<TState, TTrigger>? currentConfig;
        TransitionRule<TState, TTrigger>? rule;
        TState from, to;

        lock (_sync)
        {
            from = _state;
            _configurations.TryGetValue(from, out currentConfig);
            rule = currentConfig is null ? null : FindRuleInternal(currentConfig, trigger, context);
            if (rule is null) return false;
            to = rule.Target;
        }

        // 离开原状态
        if (currentConfig?.OnExitAsync is not null)
            await currentConfig.OnExitAsync(context).ConfigureAwait(false);

        lock (_sync)
        {
            _state = to;
        }

        // 进入新状态
        if (_configurations.TryGetValue(to, out var nextConfig) && nextConfig.OnEntryAsync is not null)
            await nextConfig.OnEntryAsync(context).ConfigureAwait(false);

        Transitioned?.Invoke(this, new StateTransition<TState, TTrigger>(from, to, trigger, context));
        return true;
    }

    public void Reset(TState state)
    {
        lock (_sync)
        {
            _state = state;
        }
    }

    private TransitionRule<TState, TTrigger>? FindRule(TTrigger trigger, object? context)
    {
        lock (_sync)
        {
            return _configurations.TryGetValue(_state, out var config)
                ? FindRuleInternal(config, trigger, context)
                : null;
        }
    }

    private static TransitionRule<TState, TTrigger>? FindRuleInternal(
        StateConfiguration<TState, TTrigger> config,
        TTrigger trigger,
        object? context)
    {
        if (!config.Rules.TryGetValue(trigger, out var rules)) return null;
        return rules.FirstOrDefault(r => SafeGuard(r.Guard, context));
    }

    private static bool SafeGuard(Func<object?, bool> guard, object? context)
    {
        try
        {
            return guard(context);
        }
        catch
        {
            // 守卫异常一律视为不通过，避免状态机被异常击穿
            return false;
        }
    }
}
