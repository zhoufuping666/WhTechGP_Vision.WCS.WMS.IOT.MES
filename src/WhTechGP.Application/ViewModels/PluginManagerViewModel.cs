using System.IO;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Plugins;
using WhTechGP.Application.Services;

namespace WhTechGP.Application.ViewModels;

/// <summary>插件管理界面中的单个插件条目。</summary>
public partial class PluginItemViewModel : ObservableObject
{
    private readonly PluginDescriptor _descriptor;
    private readonly ILanguageService? _languageService;
    private bool _enabled;

    public PluginItemViewModel(PluginDescriptor descriptor, ILanguageService? languageService = null)
    {
        _descriptor = descriptor;
        _languageService = languageService;
        _enabled = descriptor.Enabled;
    }

    /// <summary>取本地化文本；未注入语言服务时回退到资源键本身。</summary>
    private string L(string key) => _languageService?.GetString(key) ?? key;

    public PluginDescriptor Descriptor => _descriptor;

    public string Id => _descriptor.Id;

    public string Name => _descriptor.Name;

    public string Version => _descriptor.Version;

    public string Description => string.IsNullOrWhiteSpace(_descriptor.Description)
        ? L("Plugin.NoDescription")
        : _descriptor.Description;

    public string Author => string.IsNullOrWhiteSpace(_descriptor.Author) ? "-" : _descriptor.Author;

    public string? Icon => _descriptor.Icon ?? "Puzzle";

    public string FileName => _descriptor.FileName ?? "-";

    public string FileSizeText => _descriptor.FileSize <= 0
        ? "-"
        : $"{_descriptor.FileSize / 1024.0:F1} KB";

    public string ModifiedAtText => _descriptor.ModifiedAt?.ToString("yyyy-MM-dd HH:mm") ?? "-";

    public string StateText => State switch
    {
        PluginState.Loaded => L("Plugin.State.Loaded"),
        PluginState.Disabled => L("Plugin.State.Disabled"),
        PluginState.Faulted => L("Plugin.State.Faulted"),
        _ => L("Plugin.State.Pending"),
    };

    public PluginState State => _descriptor.State;

    public string? Error => _descriptor.Error;

    public bool HasError => !string.IsNullOrWhiteSpace(_descriptor.Error);

    public bool IsNew => _descriptor.IsNew;

    /// <summary>是否启用（与插件清单双向同步）。</summary>
    public bool Enabled
    {
        get => _enabled;
        set => SetProperty(ref _enabled, value);
    }

    public void RefreshState()
    {
        OnPropertyChanged(nameof(StateText));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(Error));
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(Enabled));
    }
}

/// <summary>
/// 插件管理页 ViewModel：展示插件清单、启用/禁用、重新初始化与重启提示。
/// </summary>
public partial class PluginManagerViewModel : ObservableObject
{
    private readonly IPluginManager _pluginManager;
    private readonly IWorkspaceService _workspaceService;
    private readonly ILogService _logService;
    private readonly ILanguageService? _languageService;

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private string _summary = string.Empty;

    [ObservableProperty]
    private PluginItemViewModel? _selectedPlugin;

    public ObservableCollection<PluginItemViewModel> Plugins { get; } = new();

    public PluginManagerViewModel(
        IPluginManager pluginManager,
        IWorkspaceService workspaceService,
        ILogService logService,
        ILanguageService? languageService = null)
    {
        _pluginManager = pluginManager;
        _workspaceService = workspaceService;
        _logService = logService;
        _languageService = languageService;

        _pluginManager.PluginStateChanged += OnPluginStateChanged;

        if (languageService is not null)
            languageService.LanguageChanged += OnLanguageChanged;

        StatusMessage = L("StatusReady");
        Refresh();
    }

    /// <summary>取本地化文本。</summary>
    private string L(string key) => _languageService?.GetString(key) ?? key;

    private void OnLanguageChanged(object? sender, EventArgs e) => Refresh();

    public bool RestartRequired => _pluginManager.RestartRequired;

    public string RestartHint => _pluginManager.RestartRequired
        ? string.Format(L("Plugin.RestartHintFormat"),
            string.Join("、", _pluginManager.PendingRestartPlugins))
        : string.Empty;

    [RelayCommand]
    private void Refresh()
    {
        Plugins.Clear();
        foreach (var descriptor in _pluginManager.Plugins.OrderBy(p => p.LoadOrder).ThenBy(p => p.Name))
        {
            // 这里**不能**订阅 item.PropertyChanged 来触发启停。
            // 启停会写盘（plugins.json），而 PropertyChanged 也会被「非用户操作」触发：
            // DataGrid 的模板列在虚拟化回收 / 卸载时会把 ToggleButton.IsChecked 拉回 false，
            // 双向绑定随即回写源属性，于是一次「只是渲染了一下插件管理页」就会把插件关掉。
            // 实测踩到过：一次自检把 WCS / WMS / MES / 报表中心 四个插件全部禁用写盘，
            // 表现为重启后一大片功能页消失、且日志里没有任何「禁用」操作记录。
            // 现在改成：IsChecked 单向绑定（只由 VM 推给界面），用户点击走 Click → TogglePlugin。
            Plugins.Add(new PluginItemViewModel(descriptor, _languageService));
        }

        var loaded = _pluginManager.Plugins.Count(p => p.State == PluginState.Loaded);
        Summary = string.Format(L("Plugin.SummaryFormat"),
            _pluginManager.Plugins.Count,
            loaded,
            _pluginManager.Plugins.Count(p => p.State == PluginState.Disabled),
            _pluginManager.Plugins.Count(p => p.State == PluginState.Faulted));

        OnPropertyChanged(nameof(RestartRequired));
        OnPropertyChanged(nameof(RestartHint));
        StatusMessage = string.Format(L("Plugin.ListRefreshed"), DateTime.Now);

        var newFiles = _pluginManager.ScanNewPluginFiles();
        if (newFiles.Count > 0)
            StatusMessage = string.Format(L("Plugin.NewFilesFormat"), newFiles.Count, string.Join("、", newFiles));
    }

    /// <summary>
    /// 用户点击「启用/禁用」开关时调用（由 <c>PluginManagerView</c> 的 Click 事件转发）。
    /// <para>
    /// 只接受真实点击：界面上开关是单向绑定，本方法负责把目标状态翻过来再落到插件管理器，
    /// 因此不存在「界面重绘导致的假启停」。失败时把开关回滚到原状态。
    /// </para>
    /// </summary>
    public void TogglePlugin(PluginItemViewModel item)
    {
        // 开关被点击后 UI 上已经是「新状态」，这里同步到条目，成为唯一的写入来源
        item.Enabled = !item.Enabled;

        if (item.Descriptor.State == PluginState.Faulted && item.Enabled)
        {
            item.Enabled = false;
            StatusMessage = L("Plugin.EnableFailed");
            return;
        }

        if (item.Enabled == item.Descriptor.Enabled) return;

        _pluginManager.SetEnabled(item.Id, item.Enabled);

        if (!item.Enabled)
            _workspaceService.RemovePluginPanes(item.Id);
        else
            _workspaceService.RegisterPluginPanes();

        _ = _logService.WriteAsync("Info",
            $"{(item.Enabled ? L("Plugin.EnabledLabel") : L("Plugin.DisabledLabel"))}插件：{item.Name}（{item.Id}）",
            "PluginManager");

        item.RefreshState();
        OnPropertyChanged(nameof(RestartRequired));
        OnPropertyChanged(nameof(RestartHint));
        StatusMessage = item.Enabled
            ? string.Format(L("Plugin.EnabledMsg"), item.Name)
              + (_pluginManager.RestartRequired ? L("Plugin.RestartSuffix") : "")
            : string.Format(L("Plugin.DisabledMsg"), item.Name);
    }

    [RelayCommand]
    private async Task ReinitializeAsync(PluginItemViewModel? item)
    {
        item ??= SelectedPlugin;
        if (item is null) return;

        var ok = await _pluginManager.ReinitializeAsync(item.Id);
        item.RefreshState();
        StatusMessage = ok
            ? string.Format(L("Plugin.ReinitMsg"), item.Name)
            : string.Format(L("Plugin.ReinitFailed"), item.Name);
    }

    [RelayCommand]
    private void OpenPluginFolder()
    {
        try
        {
            if (!Directory.Exists(_pluginManager.PluginDirectory))
                Directory.CreateDirectory(_pluginManager.PluginDirectory);

            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = _pluginManager.PluginDirectory,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            StatusMessage = L("Plugin.OpenFolderFailed") + "：" + ex.Message;
        }
    }

    [RelayCommand]
    private void Restart()
    {
        _pluginManager.RestartApplication();
    }

    private void OnPluginStateChanged(object? sender, PluginDescriptor descriptor)
    {
        var item = Plugins.FirstOrDefault(p => string.Equals(p.Id, descriptor.Id, StringComparison.OrdinalIgnoreCase));
        if (item is null) return;

        item.Enabled = descriptor.Enabled;
        item.RefreshState();
        OnPropertyChanged(nameof(RestartRequired));
        OnPropertyChanged(nameof(RestartHint));
    }
}
