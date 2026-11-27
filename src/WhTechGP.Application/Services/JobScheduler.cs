using WhTechGP.Core.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>后台任务执行状态。</summary>
public enum JobExecutionStatus
{
    Succeeded = 0,
    Faulted = 1,
    Skipped = 2,
    Cancelled = 3,
}

/// <summary>
/// 后台任务定义。WCS 的设备轮询、MES 的数据同步、WMS 的库存快照都通过它声明，
/// 统一获得：周期调度、并发互斥、异常隔离、失败计数、手动触发与启停。
/// </summary>
public class JobDefinition
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    /// <summary>任务名的本地化资源键（可选）。设置后可在语言切换时重新解析显示名。</summary>
    public string? NameKey { get; init; }

    /// <summary>执行体。参数为每次执行新建的 DI 作用域，避免单例服务捕获 Scoped 仓储。</summary>
    public required Func<IServiceProvider, CancellationToken, Task> Execute { get; init; }

    /// <summary>执行间隔（小于 1 秒时按 1 秒处理）。</summary>
    public TimeSpan Interval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>启动后首次执行的延迟。</summary>
    public TimeSpan StartDelay { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>是否随调度器自动启动。</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>连续失败达到该次数后自动停用（防止故障任务持续刷错误）。0 表示不限。</summary>
    public int DisableAfterFailures { get; init; } = 10;

    /// <summary>单次执行超时（超时按失败处理，避免任务挂死占住线程）。</summary>
    public TimeSpan? Timeout { get; init; }
}

/// <summary>任务运行时状态（供诊断页面展示）。</summary>
public sealed class JobStatusInfo
{
    public required string Id { get; init; }

    public required string Name { get; set; }

    /// <summary>任务名的本地化资源键（可选）。</summary>
    public string? NameKey { get; set; }

    public bool Enabled { get; set; }

    public bool IsRunning { get; set; }

    public int RunCount { get; set; }

    public int FailureCount { get; set; }

    public int ConsecutiveFailures { get; set; }

    public DateTime? LastRunAt { get; set; }

    public DateTime? LastSuccessAt { get; set; }

    public TimeSpan LastDuration { get; set; }

    public string? LastError { get; set; }

    public TimeSpan Interval { get; set; }
}

/// <summary>任务执行结果事件。</summary>
public sealed class JobExecutedEventArgs : EventArgs
{
    public required string JobId { get; init; }

    public required JobExecutionStatus Status { get; init; }

    public TimeSpan Duration { get; init; }

    public Exception? Error { get; init; }
}

/// <summary>后台任务调度器。</summary>
public interface IJobScheduler
{
    IReadOnlyList<JobStatusInfo> Jobs { get; }

    event EventHandler<JobExecutedEventArgs>? JobExecuted;

    void Register(JobDefinition definition);

    bool Unregister(string id);

    void SetEnabled(string id, bool enabled);

    /// <summary>立即触发一次（调试与「手动同步」按钮用）。</summary>
    Task<bool> TriggerAsync(string id, CancellationToken cancellationToken = default);

    Task StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// 调度器默认实现：每个任务一个独立循环，任务之间互不阻塞；
/// 单任务失败不会影响其他任务，也不会导致进程退出。
/// </summary>
public sealed class BackgroundJobScheduler : IJobScheduler
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IEventBus _eventBus;
    private readonly ILogger<BackgroundJobScheduler> _logger;
    private readonly Dictionary<string, JobEntry> _jobs = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _sync = new();
    private bool _started;

    public BackgroundJobScheduler(
        IServiceProvider serviceProvider,
        IEventBus eventBus,
        ILogger<BackgroundJobScheduler> logger)
    {
        _serviceProvider = serviceProvider;
        _eventBus = eventBus;
        _logger = logger;
    }

    public IReadOnlyList<JobStatusInfo> Jobs
    {
        get
        {
            lock (_sync)
                return _jobs.Values.Select(j => j.Status).ToList();
        }
    }

    public event EventHandler<JobExecutedEventArgs>? JobExecuted;

    public void Register(JobDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        lock (_sync)
        {
            if (_jobs.ContainsKey(definition.Id))
            {
                _logger.LogWarning("后台任务已存在，忽略重复注册：{Id}", definition.Id);
                return;
            }

            var entry = new JobEntry(definition);
            _jobs[definition.Id] = entry;
        }

        _logger.LogInformation("已注册后台任务：{Name}（{Id}，间隔 {Interval}）",
            definition.Name, definition.Id, definition.Interval);

        if (_started && definition.Enabled)
            _ = Task.Run(() => RunLoopAsync(definition.Id, CancellationToken.None));
    }

    public bool Unregister(string id)
    {
        JobEntry? entry;

        lock (_sync)
        {
            if (!_jobs.TryGetValue(id, out entry)) return false;
            _jobs.Remove(id);
        }

        entry.Cancellation?.Cancel();
        _logger.LogInformation("已移除后台任务：{Id}", id);
        return true;
    }

    public void SetEnabled(string id, bool enabled)
    {
        lock (_sync)
        {
            if (!_jobs.TryGetValue(id, out var entry)) return;
            SetEntryEnabled(entry, enabled);
        }
    }

    /// <summary>
    /// 统一启用/停用入口：必须同时更新 <see cref="JobStatusInfo.Enabled"/> 与
    /// <see cref="JobDefinition.Enabled"/>。RunLoopAsync 每次循环读的是 Definition，
    /// 只改 Status 会导致「自动停用」后任务仍被反复调度。
    /// </summary>
    private static void SetEntryEnabled(JobEntry entry, bool enabled)
    {
        entry.Status.Enabled = enabled;

        var d = entry.Definition;
        if (d.Enabled == enabled) return;

        entry.Definition = new JobDefinition
        {
            Id = d.Id,
            Name = d.Name,
            Description = d.Description,
            Execute = d.Execute,
            Interval = d.Interval,
            StartDelay = d.StartDelay,
            Enabled = enabled,
            DisableAfterFailures = d.DisableAfterFailures,
            Timeout = d.Timeout,
        };
    }

    public async Task<bool> TriggerAsync(string id, CancellationToken cancellationToken = default)
    {
        JobDefinition definition;

        lock (_sync)
        {
            if (!_jobs.TryGetValue(id, out var entry)) return false;
            definition = entry.Definition;
        }

        await ExecuteOnceAsync(definition, cancellationToken).ConfigureAwait(false);
        return true;
    }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        List<JobDefinition> enabled;

        lock (_sync)
        {
            _started = true;
            enabled = _jobs.Values
                .Where(j => j.Definition.Enabled)
                .Select(j => j.Definition)
                .ToList();
        }

        foreach (var definition in enabled)
        {
            var id = definition.Id;
            _ = Task.Run(() => RunLoopAsync(id, CancellationToken.None));
        }

        _logger.LogInformation("后台任务调度器已启动，共 {Count} 个任务", enabled.Count);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            _started = false;
            foreach (var entry in _jobs.Values)
                entry.Cancellation?.Cancel();
        }

        _logger.LogInformation("后台任务调度器已停止");
        return Task.CompletedTask;
    }

    private async Task RunLoopAsync(string id, CancellationToken cancellationToken)
    {
        JobDefinition definition;
        var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        lock (_sync)
        {
            if (!_jobs.TryGetValue(id, out var entry)) return;

            definition = entry.Definition;
            entry.Cancellation = linked;
        }

        if (definition.StartDelay > TimeSpan.Zero)
        {
            try
            {
                await Task.Delay(definition.StartDelay, linked.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        var interval = definition.Interval < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : definition.Interval;
        using var timer = new PeriodicTimer(interval);

        while (!linked.IsCancellationRequested)
        {
            JobDefinition current;

            lock (_sync)
            {
                if (!_jobs.TryGetValue(id, out var entry)) return;
                current = entry.Definition;
            }

            if (!current.Enabled)
            {
                await WaitNextTickAsync(timer, linked.Token);
                continue;
            }

            await ExecuteOnceAsync(current, linked.Token).ConfigureAwait(false);
            await WaitNextTickAsync(timer, linked.Token);
        }

        static async Task WaitNextTickAsync(PeriodicTimer timer, CancellationToken token)
        {
            try
            {
                await timer.WaitForNextTickAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // 调度停止
            }
        }
    }

    private async Task ExecuteOnceAsync(JobDefinition definition, CancellationToken cancellationToken)
    {
        JobEntry? entry;

        lock (_sync)
        {
            _jobs.TryGetValue(definition.Id, out entry);
        }

        if (entry is null) return;

        // 上一次尚未结束则跳过，避免慢任务堆积（典型：设备无响应导致轮询积压）
        if (entry.Status.IsRunning)
        {
            RaiseExecuted(definition.Id, JobExecutionStatus.Skipped, TimeSpan.Zero, null);
            return;
        }

        var startedAt = DateTime.Now;

        lock (_sync)
        {
            entry.Status.IsRunning = true;
            entry.Status.LastRunAt = startedAt;
        }

        try
        {
            using var timeoutCts = definition.Timeout is null
                ? null
                : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            if (timeoutCts is not null) timeoutCts.CancelAfter(definition.Timeout!.Value);

            var token = timeoutCts?.Token ?? cancellationToken;

            // 每次执行创建独立作用域：Scoped 仓储/UnitOfWork 的正确生命周期
            using var scope = _serviceProvider.CreateScope();
            await definition.Execute(scope.ServiceProvider, token).ConfigureAwait(false);

            var duration = DateTime.Now - startedAt;

            lock (_sync)
            {
                entry.Status.RunCount++;
                entry.Status.ConsecutiveFailures = 0;
                entry.Status.LastSuccessAt = DateTime.Now;
                entry.Status.LastDuration = duration;
                entry.Status.LastError = null;
            }

            RaiseExecuted(definition.Id, JobExecutionStatus.Succeeded, duration, null);
        }
        catch (OperationCanceledException)
        {
            lock (_sync)
            {
                entry.Status.LastDuration = DateTime.Now - startedAt;
            }

            RaiseExecuted(definition.Id, JobExecutionStatus.Cancelled, DateTime.Now - startedAt, null);
        }
        catch (Exception ex)
        {
            var duration = DateTime.Now - startedAt;

            lock (_sync)
            {
                entry.Status.FailureCount++;
                entry.Status.ConsecutiveFailures++;
                entry.Status.LastError = ex.Message;
                entry.Status.LastDuration = duration;

                if (definition.DisableAfterFailures > 0
                    && entry.Status.ConsecutiveFailures >= definition.DisableAfterFailures)
                {
                    SetEntryEnabled(entry, false);
                    _logger.LogError(ex, "后台任务 {Name} 连续失败 {Count} 次，已自动停用",
                        definition.Name, entry.Status.ConsecutiveFailures);
                }
            }

            _logger.LogError(ex, "后台任务 {Name} 执行失败", definition.Name);
            RaiseExecuted(definition.Id, JobExecutionStatus.Faulted, duration, ex);
        }
        finally
        {
            lock (_sync)
            {
                entry.Status.IsRunning = false;
            }
        }
    }

    private void RaiseExecuted(string jobId, JobExecutionStatus status, TimeSpan duration, Exception? error)
    {
        var args = new JobExecutedEventArgs { JobId = jobId, Status = status, Duration = duration, Error = error };

        try
        {
            JobExecuted?.Invoke(this, args);
            _eventBus.Publish(new JobExecutedNotification(jobId, status, duration, error?.Message));
        }
        catch
        {
            // 事件处理异常不影响调度
        }
    }

    private sealed class JobEntry
    {
        public JobEntry(JobDefinition definition)
        {
            Definition = definition;
            Status = new JobStatusInfo
            {
                Id = definition.Id,
                Name = definition.Name,
                NameKey = definition.NameKey,
                Enabled = definition.Enabled,
                Interval = definition.Interval,
            };
        }

        public JobDefinition Definition { get; set; }

        public JobStatusInfo Status { get; }

        public CancellationTokenSource? Cancellation { get; set; }
    }
}

/// <summary>任务执行完成通知（供 UI 状态栏与告警中心订阅）。</summary>
public sealed record JobExecutedNotification(string JobId, JobExecutionStatus Status, TimeSpan Duration, string? Error);
