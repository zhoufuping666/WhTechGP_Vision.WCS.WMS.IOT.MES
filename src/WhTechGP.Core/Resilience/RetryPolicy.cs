namespace WhTechGP.Core.Resilience;

/// <summary>
/// 重试策略（不引入 Polly，保持内核零依赖；API 语义与 Polly 对齐）。
/// 用于数据库连接恢复、设备通信重试、接口调用补偿等长期运行场景。
/// </summary>
public class RetryPolicy
{
    /// <summary>最大重试次数（不含首次执行）。</summary>
    public int MaxRetries { get; init; } = 3;

    /// <summary>首次重试延迟。</summary>
    public TimeSpan InitialDelay { get; init; } = TimeSpan.FromMilliseconds(200);

    /// <summary>退避倍数（指数退避）。</summary>
    public double BackoffFactor { get; init; } = 2.0;

    /// <summary>单次重试最大延迟上限，避免无限增长。</summary>
    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>是否加入随机抖动，避免大量客户端同时重试造成雪崩。</summary>
    public bool UseJitter { get; init; } = true;

    /// <summary>哪些异常才重试（为空则全部重试）。</summary>
    public Func<Exception, bool>? ShouldRetry { get; init; }

    /// <summary>每次重试前的回调（用于写日志）。</summary>
    public Action<int, Exception>? OnRetry { get; init; }

    public static RetryPolicy Default => new();

    /// <summary>永不重试（快速失败）。</summary>
    public static RetryPolicy None => new() { MaxRetries = 0 };

    /// <summary>适合设备通信：5 次重试、300ms 起、2 倍退避、上限 10s。</summary>
    public static RetryPolicy ForDevice => new()
    {
        MaxRetries = 5,
        InitialDelay = TimeSpan.FromMilliseconds(300),
        BackoffFactor = 2.0,
        MaxDelay = TimeSpan.FromSeconds(10),
        UseJitter = true,
    };

    /// <summary>适合数据库/网络：3 次重试、500ms 起、上限 5s。</summary>
    public static RetryPolicy ForNetwork => new()
    {
        MaxRetries = 3,
        InitialDelay = TimeSpan.FromMilliseconds(500),
        BackoffFactor = 2.0,
        MaxDelay = TimeSpan.FromSeconds(5),
    };

    internal TimeSpan GetDelay(int attempt)
    {
        var milliseconds = InitialDelay.TotalMilliseconds * Math.Pow(BackoffFactor, attempt);
        milliseconds = Math.Min(milliseconds, MaxDelay.TotalMilliseconds);

        if (UseJitter)
        {
            // ±20% 抖动
            var jitter = milliseconds * 0.2 * (Random.Shared.NextDouble() * 2 - 1);
            milliseconds += jitter;
        }

        return TimeSpan.FromMilliseconds(Math.Max(0, milliseconds));
    }
}

/// <summary><see cref="RetryPolicy"/> 的执行扩展。</summary>
public static class RetryPolicyExtensions
{
    /// <summary>同步执行并在失败时按策略重试。</summary>
    public static T Execute<T>(this RetryPolicy policy, Func<T> action, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return action();
            }
            catch (Exception ex) when (attempt < policy.MaxRetries && ShouldRetry(policy, ex))
            {
                policy.OnRetry?.Invoke(attempt + 1, ex);
                Sleep(policy.GetDelay(attempt), cancellationToken);
            }
        }
    }

    /// <summary>无返回值版本。</summary>
    public static void Execute(this RetryPolicy policy, Action action, CancellationToken cancellationToken = default)
        => policy.Execute(() =>
        {
            action();
            return true;
        }, cancellationToken);

    /// <summary>异步执行并在失败时按策略重试。</summary>
    public static async Task<T> ExecuteAsync<T>(
        this RetryPolicy policy,
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await action(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException && attempt < policy.MaxRetries && ShouldRetry(policy, ex))
            {
                policy.OnRetry?.Invoke(attempt + 1, ex);
                await Task.Delay(policy.GetDelay(attempt), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>异步无返回值版本。</summary>
    public static async Task ExecuteAsync(
        this RetryPolicy policy,
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default)
        => await policy.ExecuteAsync(async ct =>
        {
            await action(ct).ConfigureAwait(false);
            return true;
        }, cancellationToken).ConfigureAwait(false);

    private static bool ShouldRetry(RetryPolicy policy, Exception ex) => policy.ShouldRetry?.Invoke(ex) ?? true;

    private static void Sleep(TimeSpan delay, CancellationToken cancellationToken)
    {
        // 同步上下文（如设备握手）无法 await，用 Wait 保证阻塞语义
        Task.Delay(delay, cancellationToken).GetAwaiter().GetResult();
    }
}
