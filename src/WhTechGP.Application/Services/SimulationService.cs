using WhTechGP.Core;
using WhTechGP.Core.Identity;
using WhTechGP.Core.Messaging;
using WhTechGP.Core.Simulation;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>
/// 全局仿真服务：平台唯一的仿真状态源。
/// <para>
/// 设计取舍（与 PF 那套“改标志位 + ReloadAll”不同）：
/// 1）状态先落库再广播，重启后仍保持，避免“上次开了仿真，这次忘了”；
/// 2）每次切换写审计（谁、什么时候、从什么状态到什么状态、为什么），现场可追溯；
/// 3）真实设备在连接入口主动拒绝，而不是靠各设备自己记得判断；
/// 4）切换时通过 <see cref="SimulationRuntime.Changed"/> 通知旧插件断开真实设备。
/// </para>
/// </summary>
public sealed class SimulationService : ISimulationService
{
    private const string Category = "Platform";
    private const string EnabledKey = "Simulation.Enabled";
    private const string ScenarioKey = "Simulation.Scenario";

    private readonly ISettingService _settings;
    private readonly IAuditService _audit;
    private readonly INotificationService _notifications;
    private readonly IEventBus _eventBus;
    private readonly ICurrentUserContext _currentUser;
    private readonly ILogger<SimulationService> _logger;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile bool _enabled;
    private string? _scenario;
    private DateTime? _changedAt;

    public SimulationService(
        ISettingService settings,
        IAuditService audit,
        INotificationService notifications,
        IEventBus eventBus,
        ICurrentUserContext currentUser,
        ILogger<SimulationService> logger)
    {
        _settings = settings;
        _audit = audit;
        _notifications = notifications;
        _eventBus = eventBus;
        _currentUser = currentUser;
        _logger = logger;
    }

    public bool IsEnabled => _enabled;

    public string? Scenario => _scenario;

    public DateTime? ChangedAt => _changedAt;

    public event EventHandler<SimulationChangedEventArgs>? Changed;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var enabled = await _settings
                .GetAsync(EnabledKey, false, Category, cancellationToken)
                .ConfigureAwait(false);

            var scenario = await _settings
                .GetAsync(ScenarioKey, (string?)null, Category, cancellationToken)
                .ConfigureAwait(false);

            _enabled = enabled;
            _scenario = scenario;
            _changedAt = enabled ? DateTime.Now : null;

            SimulationRuntime.Apply(enabled, scenario);

            if (enabled)
                _logger.LogWarning("全局仿真模式已从配置恢复为开启状态");
        }
        catch (Exception ex)
        {
            // 配置库不可用时按“关闭仿真”处理：宁可让真实设备可用，也不能静默进入仿真
            _enabled = false;
            _scenario = null;
            SimulationRuntime.Apply(false, null);
            _logger.LogWarning(ex, "读取全局仿真配置失败，已按关闭仿真处理");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SetEnabledAsync(bool enabled, string? scenario = null, string? reason = null,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var oldEnabled = _enabled;
            var oldScenario = _scenario;

            if (oldEnabled == enabled && string.Equals(oldScenario, scenario, StringComparison.Ordinal))
                return;

            var changedAt = DateTime.Now;
            _enabled = enabled;
            _scenario = scenario;
            _changedAt = changedAt;

            // 先切运行时状态：旧插件在切换瞬间就能看到新值，避免“界面上已开、设备还在连”
            SimulationRuntime.Apply(enabled, scenario);

            try
            {
                await _settings.SetAsync(EnabledKey, enabled ? "true" : "false", Category,
                    "全局仿真开关：开启后真实设备连接被阻止", cancellationToken).ConfigureAwait(false);

                await _settings.SetAsync(ScenarioKey, scenario, Category,
                    "全局仿真场景名", cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // 配置写失败不回滚状态：本次运行必须与用户看到的一致，只记录问题供下次修正
                _logger.LogWarning(ex, "持久化全局仿真状态失败，本次运行仍按切换后的状态执行");
            }

            try
            {
                await _audit.LogAsync(
                    action: enabled ? "Simulation.Enable" : "Simulation.Disable",
                    entityName: "Platform",
                    entityId: "GlobalSimulation",
                    description: string.IsNullOrWhiteSpace(reason)
                        ? (enabled ? "开启全局仿真" : "关闭全局仿真")
                        : reason,
                    oldValue: oldEnabled ? "On" : "Off",
                    newValue: enabled ? "On" : "Off",
                    cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "写入仿真切换审计失败");
            }

            if (enabled)
            {
                _notifications.Warning(
                    "全局仿真模式已开启：真实相机/设备连接已被阻止，请勿用于正式生产。",
                    "Simulation");
            }
            else
            {
                _notifications.Info("全局仿真模式已关闭：设备将恢复真实连接。", "Simulation");
            }

            _eventBus.Publish(new SimulationModeChangedNotification(enabled, scenario, reason, changedAt));

            _logger.LogWarning("全局仿真模式切换：{Old} → {New}，操作人={User}，原因={Reason}",
                oldEnabled ? "On" : "Off", enabled ? "On" : "Off",
                _currentUser.UserName ?? "SYSTEM", reason ?? "-");

            try
            {
                Changed?.Invoke(this, new SimulationChangedEventArgs(enabled, scenario, reason, changedAt));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "广播仿真状态变化失败");
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task SetScenarioAsync(string? scenario, CancellationToken cancellationToken = default)
        => SetEnabledAsync(_enabled, scenario, "切换仿真场景", cancellationToken);
}

/// <summary>仿真模式变化通知（供 UI / 插件通过事件总线订阅）。</summary>
public sealed record SimulationModeChangedNotification(
    bool IsEnabled,
    string? Scenario,
    string? Reason,
    DateTime ChangedAt);
