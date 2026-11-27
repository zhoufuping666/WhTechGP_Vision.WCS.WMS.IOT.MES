using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Core;
using WhTechGP.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Application.ViewModels;

/// <summary>
/// 系统监控中心：健康检查、后台任务、告警、运行配置的统一运维面板。
/// 长期运行的 MES/WCS 需要一个「系统现在到底怎么样」的全局视图，而不是各自去查日志。
/// </summary>
public partial class SystemMonitorViewModel : ObservableObject, IDisposable
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHealthCheckService _healthCheckService;
    private readonly IJobScheduler _jobScheduler;
    private readonly IAlarmService _alarmService;
    private readonly ISettingService _settingService;
    private readonly INotificationService _notificationService;
    private readonly ILanguageService? _languageService;
    private readonly System.Windows.Threading.DispatcherTimer _refreshTimer;
    private bool _disposed;

    public ObservableCollection<HealthCheckResult> HealthResults { get; } = new();
    public ObservableCollection<JobStatusInfo> Jobs { get; } = new();
    public ObservableCollection<AlarmEntry> Alarms { get; } = new();
    public ObservableCollection<SystemSetting> Settings { get; } = new();

    public SystemMonitorViewModel(
        IServiceScopeFactory scopeFactory,
        IHealthCheckService healthCheckService,
        IJobScheduler jobScheduler,
        IAlarmService alarmService,
        ISettingService settingService,
        INotificationService notificationService,
        ILanguageService? languageService = null)
    {
        _scopeFactory = scopeFactory;
        _healthCheckService = healthCheckService;
        _jobScheduler = jobScheduler;
        _alarmService = alarmService;
        _settingService = settingService;
        _notificationService = notificationService;
        _languageService = languageService;

        if (languageService is not null)
            languageService.LanguageChanged += OnLanguageChanged;

        StatusMessage = L("StatusReady");

        // 10 秒自动刷新（运维面板无需更高频率）
        _refreshTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(10),
        };
        _refreshTimer.Tick += async (_, _) => await RefreshAsync();
        _refreshTimer.Start();
    }

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private long _activeAlarmCount;

    [ObservableProperty]
    private int _runningJobCount;

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private SystemSetting? _selectedSetting;

    [ObservableProperty]
    private string _settingEditValue = string.Empty;

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (IsBusy) return;

        IsBusy = true;
        try
        {
            await LoadHealthAsync();
            LoadJobsAsync();
            await LoadAlarmsAsync();
            await LoadSettingsAsync();
            StatusMessage = string.Format(L("Monitor.RefreshedAt"), DateTime.Now);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadHealthAsync()
    {
        var results = await _healthCheckService.CheckAllAsync();
        HealthResults.Clear();
        foreach (var r in results) HealthResults.Add(r);
    }

    private void LoadJobsAsync()
    {
        Jobs.Clear();
        foreach (var j in _jobScheduler.Jobs.OrderBy(j => j.Name)) Jobs.Add(j);
        RunningJobCount = Jobs.Count(j => j.IsRunning);
    }

    private async Task LoadAlarmsAsync()
    {
        var alarms = await _alarmService.QueryAsync(null, null, 300);
        Alarms.Clear();
        foreach (var a in alarms) Alarms.Add(a);

        ActiveAlarmCount = await _alarmService.CountActiveAsync();
    }

    private async Task LoadSettingsAsync()
    {
        var settings = await _settingService.GetAllAsync();
        Settings.Clear();
        foreach (var s in settings) Settings.Add(s);
    }

    [RelayCommand]
    private async Task AcknowledgeAlarmAsync(AlarmEntry? alarm)
    {
        if (alarm is null) return;

        var ok = await _alarmService.AcknowledgeAsync(alarm.Id);
        StatusMessage = ok
            ? string.Format(L("Monitor.AlarmAcked"), alarm.Code)
            : L("Monitor.AlarmAckFailed");
        await LoadAlarmsAsync();
    }

    [RelayCommand]
    private async Task ClearAlarmAsync(AlarmEntry? alarm)
    {
        if (alarm is null) return;

        var count = await _alarmService.ClearAsync(alarm.Code);
        StatusMessage = string.Format(L("Monitor.AlarmsCleared"), count);
        await LoadAlarmsAsync();
    }

    [RelayCommand]
    private async Task TriggerJobAsync(JobStatusInfo? job)
    {
        if (job is null) return;

        var ok = await _jobScheduler.TriggerAsync(job.Id);
        StatusMessage = ok
            ? string.Format(L("Monitor.JobTriggered"), job.Name)
            : L("Monitor.JobNotFound");
        LoadJobsAsync();
        await Task.CompletedTask;
    }

    [RelayCommand]
    private void ToggleJob(JobStatusInfo? job)
    {
        if (job is null) return;

        var enabled = !job.Enabled;
        _jobScheduler.SetEnabled(job.Id, enabled);
        StatusMessage = string.Format(L("Monitor.JobToggled"), job.Name,
            enabled ? L("Monitor.JobStateOn") : L("Monitor.JobStateOff"));
        LoadJobsAsync();
    }

    partial void OnSelectedSettingChanged(SystemSetting? value)
    {
        SettingEditValue = value?.Value ?? string.Empty;
    }

    [RelayCommand]
    private async Task SaveSettingAsync()
    {
        if (SelectedSetting is null) return;

        SelectedSetting.Value = SettingEditValue;
        var result = await _settingService.SaveAsync(SelectedSetting);

        StatusMessage = result.Message;
        if (result.IsSuccess) _notificationService.Success(L("Monitor.ConfigSaved"), L("Monitor.TitleShort"));
        else _notificationService.Error(result.Message, L("Monitor.TitleShort"));

        await LoadSettingsAsync();
    }

    [RelayCommand]
    private async Task ResetSettingAsync(SystemSetting? setting)
    {
        if (setting is null) return;

        setting.Value = setting.DefaultValue;
        var result = await _settingService.SaveAsync(setting);
        StatusMessage = result.Message;
        await LoadSettingsAsync();
    }

    /// <summary>取本地化文本；未注入语言服务时回退到资源键本身。</summary>
    private string L(string key) => _languageService?.GetString(key) ?? key;

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        // 后台任务名由 AppHost 重新解析，这里重建集合让界面重新读取显示名
        LoadJobsAsync();
        StatusMessage = L("StatusReady");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _refreshTimer.Stop();

        if (_languageService is not null)
            _languageService.LanguageChanged -= OnLanguageChanged;
    }
}
