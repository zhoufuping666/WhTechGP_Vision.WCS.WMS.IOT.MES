using WhTechGP.Core.Messaging;
using WhTechGP.Core.Simulation;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Infrastructure.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>
/// 应用宿主：统一编排「启动 → 运行 → 退出」三个阶段，
/// 取代散落在 App.xaml.cs 各处的一堆 <c>_ = Task.Run(...)</c>。
/// <para>
/// 长期运行的工业软件必须有明确的启动/关闭顺序：
/// 建表 → 起后台任务 → 起健康巡检；退出时先停任务再释放资源，避免写到一半被强杀。
/// </para>
/// </summary>
public interface IAppHost
{
    bool IsRunning { get; }

    /// <summary>启动平台后台能力（应在登录窗口显示前调用）。</summary>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <summary>优雅停止（停任务 → 关插件 → 释放资源）。</summary>
    Task StopAsync(CancellationToken cancellationToken = default);

    /// <summary>是否已完成启动自检（供状态栏显示）。</summary>
    bool IsHealthy { get; }
}

public sealed class AppHost : IAppHost
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IJobScheduler _jobScheduler;
    private readonly IHealthCheckService _healthCheckService;
    private readonly IAlarmService _alarmService;
    private readonly INotificationService _notificationService;
    private readonly IEventBus _eventBus;
    private readonly ISimulationService _simulation;
    private readonly ILogger<AppHost> _logger;
    private readonly ILanguageService? _languageService;
    private readonly object _sync = new();
    private bool _started;
    private bool _stopping;

    public AppHost(
        IServiceProvider serviceProvider,
        IJobScheduler jobScheduler,
        IHealthCheckService healthCheckService,
        IAlarmService alarmService,
        INotificationService notificationService,
        IEventBus eventBus,
        ISimulationService simulation,
        ILogger<AppHost> logger,
        ILanguageService? languageService = null)
    {
        _serviceProvider = serviceProvider;
        _jobScheduler = jobScheduler;
        _healthCheckService = healthCheckService;
        _alarmService = alarmService;
        _notificationService = notificationService;
        _eventBus = eventBus;
        _simulation = simulation;
        _logger = logger;
        _languageService = languageService;

        if (languageService is not null)
            languageService.LanguageChanged += OnLanguageChanged;
    }

    public bool IsRunning
    {
        get
        {
            lock (_sync) return _started && !_stopping;
        }
    }

    public bool IsHealthy => _healthCheckService.IsHealthy;

    /// <summary>数据库不可用时自动置位，界面据此提示。</summary>
    public bool IsDatabaseAvailable { get; private set; }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            if (_started) return;
            _started = true;
        }

        _logger.LogInformation("平台宿主启动中…");

        // 1）确保平台表存在（settings / alarms / audit_logs / sequences / role_permissions）
        await EnsurePlatformTablesAsync(cancellationToken).ConfigureAwait(false);

        // 1.1）恢复全局仿真状态。必须在后台任务/插件动作之前完成：
        //      仿真开着时，任何设备连接都应当被拦截，而不是等第一次采集才发现。
        await _simulation.InitializeAsync(cancellationToken).ConfigureAwait(false);

        // 2）注册平台内置后台任务
        RegisterBuiltInJobs();

        // 3）启动调度器
        await _jobScheduler.StartAsync(cancellationToken).ConfigureAwait(false);

        // 4）首次健康巡检
        var results = await _healthCheckService.CheckAllAsync(cancellationToken).ConfigureAwait(false);
        IsDatabaseAvailable = results.FirstOrDefault(r => r.Name == "Database")?.Healthy ?? false;

        foreach (var result in results.Where(r => !r.Healthy))
            _notificationService.Warning($"{result.Name}：{result.Message}", L("Monitor.HealthCheck"));

        // 5）订阅全局事件（任务失败 → 告警；告警 → 通知）
        _jobScheduler.JobExecuted += OnJobExecuted;
        SubscribeAlarms();

        _logger.LogInformation("平台宿主已启动，健康状态：{Healthy}", IsHealthy ? "正常" : "存在异常");
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            if (_stopping) return;
            _stopping = true;
        }

        _logger.LogInformation("平台宿主停止中…");

        _jobScheduler.JobExecuted -= OnJobExecuted;

        try
        {
            await _jobScheduler.StopAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "停止后台任务调度器时出错");
        }

        lock (_sync)
        {
            _started = false;
            _stopping = false;
        }

        _logger.LogInformation("平台宿主已停止");
    }

    #region 内置任务

    private void RegisterBuiltInJobs()
    {
        // 任务名与说明按当前语言生成；语言切换后由 OnLanguageChanged 重新解析

        // 健康巡检：每 60s 检查一次，数据库断开时自动告警并在恢复后消除
        _jobScheduler.Register(new JobDefinition
        {
            Id = "platform.healthCheck",
            Name = L("Job.HealthCheck.Name"),
            Description = L("Job.HealthCheck.Desc"),
            NameKey = "Job.HealthCheck.Name",
            Interval = TimeSpan.FromSeconds(60),
            StartDelay = TimeSpan.FromSeconds(10),
            Timeout = TimeSpan.FromSeconds(30),
            Execute = async (sp, ct) =>
            {
                var health = sp.GetRequiredService<IHealthCheckService>();
                var alarms = sp.GetRequiredService<IAlarmService>();

                var results = await health.CheckAllAsync(ct);
                var database = results.FirstOrDefault(r => string.Equals(r.Name, "Database", StringComparison.OrdinalIgnoreCase));

                if (database is { Healthy: false })
                    await alarms.RaiseAsync("SYS.DB.OFFLINE", "Database", "Critical", database.Message);
                else
                    await alarms.ClearAsync("SYS.DB.OFFLINE");
            },
        });

        // 日志清理：每天清理一次 30 天前的日志，防止长期运行把表撑爆
        _jobScheduler.Register(new JobDefinition
        {
            Id = "platform.logCleanup",
            Name = L("Job.LogCleanup.Name"),
            Description = L("Job.LogCleanup.Desc"),
            NameKey = "Job.LogCleanup.Name",
            Interval = TimeSpan.FromHours(24),
            StartDelay = TimeSpan.FromMinutes(2),
            Timeout = TimeSpan.FromMinutes(5),
            Execute = async (sp, ct) =>
            {
                var logs = sp.GetRequiredService<ILogService>();
                var removed = await logs.CleanupAsync(DateTime.Now.AddDays(-30));
                if (removed > 0)
                    sp.GetRequiredService<INotificationService>()
                      .Info(string.Format(L("Job.LogCleanup.Result"), removed), L("Job.LogMaintenance"));
            },
        });

        // 告警自动消除兜底：清理超过 7 天仍未处理的告警，避免历史告警无限堆积
        _jobScheduler.Register(new JobDefinition
        {
            Id = "platform.alarmCleanup",
            Name = L("Job.AlarmArchive.Name"),
            Description = L("Job.AlarmArchive.Desc"),
            NameKey = "Job.AlarmArchive.Name",
            Interval = TimeSpan.FromHours(12),
            StartDelay = TimeSpan.FromMinutes(5),
            Execute = async (sp, ct) =>
            {
                using var scope = sp.CreateScope();
                var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();
                await repo.ClearAlarmsAsync(null, null);
            },
        });
    }

    /// <summary>取本地化文本；未注入语言服务时回退到资源键本身。</summary>
    private string L(string key) => _languageService?.GetString(key) ?? key;

    private void OnLanguageChanged(object? sender, EventArgs e) => LocalizeBuiltInJobs();

    /// <summary>语言切换后刷新内置任务名（系统监控的「任务」列直接显示它）。</summary>
    private void LocalizeBuiltInJobs()
    {
        if (_languageService is null) return;

        foreach (var job in _jobScheduler.Jobs)
        {
            if (string.IsNullOrWhiteSpace(job.NameKey)) continue;

            var localized = _languageService.GetStringOrNull(job.NameKey!);
            if (!string.IsNullOrEmpty(localized)) job.Name = localized!;
        }
    }

    #endregion

    private async Task EnsurePlatformTablesAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();
            await repo.EnsurePlatformTablesAsync(cancellationToken);

            IsDatabaseAvailable = true;
        }
        catch (Exception ex)
        {
            IsDatabaseAvailable = false;
            _logger.LogWarning(ex, "确保平台表存在时失败（数据库可能不可用，稍后可通过健康检查恢复）");
        }
    }

    private void OnJobExecuted(object? sender, JobExecutedEventArgs e)
    {
        if (e.Status != JobExecutionStatus.Faulted) return;

        _ = _alarmService.RaiseAsync(
            $"JOB.{e.JobId}.FAILED",
            "JobScheduler",
            "Error",
            e.Error?.Message ?? "后台任务执行失败");
    }

    private void SubscribeAlarms()
    {
        // 告警 → 界面通知（弱引用的总线订阅不会阻止插件卸载）
        _eventBus.Subscribe<AlarmRaisedNotification>(n =>
            _notificationService.Warning($"[{n.Source}] {n.Message}", "告警"));
    }
}
