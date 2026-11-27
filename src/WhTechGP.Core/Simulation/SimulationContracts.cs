namespace WhTechGP.Core.Simulation;

/// <summary>
/// 全局仿真开关的契约。
/// <para>
/// 仿真不是“让界面看起来能点”，而是**明确切断真实设备、只允许虚拟设备工作**：
/// 现场调试与演示可以没有相机/PLC，但绝不能因为忘了关仿真而把真实设备动作藏起来。
/// 因此该状态必须满足三点：单一事实来源、切换留审计、界面上持续可见。
/// </para>
/// </summary>
public interface ISimulationService
{
    /// <summary>当前是否处于全局仿真模式。</summary>
    bool IsEnabled { get; }

    /// <summary>当前仿真场景名（可为空，用于区分“空跑”“回放图片”等场景）。</summary>
    string? Scenario { get; }

    /// <summary>最近一次切换时间。</summary>
    DateTime? ChangedAt { get; }

    /// <summary>状态变化事件（可能来自非 UI 线程，订阅方自行切回 UI 线程）。</summary>
    event EventHandler<SimulationChangedEventArgs>? Changed;

    /// <summary>从持久化配置恢复状态（应用启动早期调用；可重复调用）。</summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 切换仿真模式。切换会写配置、写审计并广播事件；重复设置同一状态为空操作。
    /// </summary>
    /// <param name="enabled">目标状态。</param>
    /// <param name="scenario">场景名，可为空。</param>
    /// <param name="reason">切换原因（写入审计，便于现场追溯是谁、为什么切的）。</param>
    Task SetEnabledAsync(bool enabled, string? scenario = null, string? reason = null,
        CancellationToken cancellationToken = default);

    /// <summary>只更新场景名，不改变开关状态。</summary>
    Task SetScenarioAsync(string? scenario, CancellationToken cancellationToken = default);
}

/// <summary>仿真状态变化参数。</summary>
public sealed record SimulationChangedEventArgs(
    bool IsEnabled,
    string? Scenario,
    string? Reason,
    DateTime ChangedAt);

/// <summary>
/// 可选契约：需要感知仿真切换的设备/插件实现它，由平台在切换时通知。
/// <para>
/// 不实现也不会被平台强杀——设备仍可通过 <see cref="SimulationRuntime.IsEnabled"/> 主动判断；
/// 这个接口只是给“需要在切换瞬间断开连接/切换数据源”的设备一个统一入口。
/// </para>
/// </summary>
public interface ISimulationAware
{
    /// <summary>组件名（日志/审计里区分是哪个设备）。</summary>
    string SimulationComponent { get; }

    /// <summary>仿真状态变化回调。</summary>
    Task OnSimulationChangedAsync(bool enabled, CancellationToken cancellationToken = default);
}

/// <summary>
/// 给旧代码（视觉域 VM.Start 等不经过 DI 的代码）用的静态桥。
/// <para>
/// 平台服务是唯一写入方；业务代码只读 <see cref="IsEnabled"/>。
/// 旧插件没有构造函数注入，靠这个桥在 <c>ConnectDev</c> 这类入口判断即可，
/// 不必为了一个开关把整套老代码改成 DI。
/// </para>
/// </summary>
public static class SimulationRuntime
{
    private static int _enabled;

    /// <summary>当前是否仿真。无锁读取，切换频率极低。</summary>
    public static bool IsEnabled => Volatile.Read(ref _enabled) == 1;

    /// <summary>当前场景名。</summary>
    public static string? Scenario { get; private set; }

    /// <summary>状态变化通知（参数为是否开启）。仅由平台服务触发。</summary>
    public static event Action<bool>? Changed;

    /// <summary>
    /// 应用状态。**只允许 <c>ISimulationService</c> 实现调用**，业务代码不要直接写。
    /// </summary>
    public static void Apply(bool enabled, string? scenario)
    {
        var changed = IsEnabled != enabled;
        Scenario = scenario;
        Volatile.Write(ref _enabled, enabled ? 1 : 0);

        if (changed)
        {
            try { Changed?.Invoke(enabled); }
            catch { /* 订阅者异常不能影响平台状态切换 */ }
        }
    }

    /// <summary>
    /// 真实设备入口的统一拦截：仿真开启时直接抛异常，调用方据此中止连接。
    /// </summary>
    public static void EnsureRealDeviceAllowed(string component)
    {
        if (!IsEnabled) return;

        throw new SimulationBlockedException(
            $"全局仿真模式已开启，已阻止真实设备连接：{component}。请关闭仿真，或改用对应的虚拟设备。");
    }
}

/// <summary>仿真模式下尝试连接真实设备时抛出。</summary>
public sealed class SimulationBlockedException : InvalidOperationException
{
    public SimulationBlockedException(string message) : base(message)
    {
    }
}
