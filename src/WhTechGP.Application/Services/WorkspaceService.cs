using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using WhTechGP.Application.Models;
using WhTechGP.Application.Plugins;
using WhTechGP.Docking;
using WhTechGP.Docking.ViewModels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>
/// 工作区服务：把停靠框架（AvalonDock）接入应用层，
/// 负责文档页打开、插件面板注册、布局持久化与视图菜单数据。
/// </summary>
public interface IWorkspaceService
{
    /// <summary>工作区 VM（供主窗口绑定）。</summary>
    DockWorkspaceViewModel Workspace { get; }

    /// <summary>已注册面板（视图菜单数据源）。</summary>
    IReadOnlyList<PaneViewModel> Panes { get; }

    /// <summary>布局文件路径。</summary>
    string LayoutFilePath { get; }

    /// <summary>初始化工作区（设置布局文件路径并注册插件面板）。</summary>
    void Initialize(string? layoutDirectory = null);

    /// <summary>注册插件贡献的停靠面板。</summary>
    void RegisterPluginPanes();

    /// <summary>移除某个插件贡献的全部面板。</summary>
    void RemovePluginPanes(string pluginId);

    /// <summary>在工作区打开菜单项对应的页面（已打开则激活）。</summary>
    PaneViewModel? OpenMenuPage(NavigationItem item, bool allowMultiple = false);

    /// <summary>
    /// 判断菜单项对应的页面/面板当前是否已经打开。
    /// 用于「切换大模块时自动打开该模块的首页」——已打开就别重复抢占当前标签。
    /// </summary>
    bool IsMenuPageOpen(NavigationItem item);

    /// <summary>按定义打开一个面板。</summary>
    PaneViewModel? OpenPane(DockPaneDefinition definition);

    /// <summary>关闭指定 Key 的面板（插件内部「确定/取消」按钮用）。</summary>
    void ClosePane(string key);

    /// <summary>关闭全部文档。</summary>
    void CloseAllDocuments();

    /// <summary>保存当前布局。</summary>
    bool SaveLayout();

    /// <summary>重新载入已保存布局。</summary>
    bool LoadLayout();

    /// <summary>重置为默认布局。</summary>
    bool ResetLayout();

    /// <summary>活动文档标题（用于窗口标题栏/状态栏）。</summary>
    string ActiveDocumentTitle { get; }

    /// <summary>
    /// 按当前语言重新解析所有已注册/已打开面板的标题。
    /// 语言切换后由主窗口调用——标签页标题在创建时就固化了，不刷新会停在旧语言。
    /// </summary>
    void LocalizePanes();
}

public class WorkspaceService : IWorkspaceService
{
    /// <summary>菜单引用已注册停靠面板的 WpfTypeName 前缀约定。</summary>
    public const string PaneKeyPrefix = "pane:";

    /// <summary>菜单一次打开一组面板（同屏多区工作台）的前缀约定。</summary>
    public const string PaneGroupPrefix = "pane-group:";

    private readonly IServiceProvider _serviceProvider;
    private readonly IPluginManager _pluginManager;
    private readonly IEnumerable<IDockContributor> _dockContributors;
    private readonly INavigationService _navigationService;
    private readonly ILanguageService _languageService;
    private readonly ILogger<WorkspaceService>? _logger;
    private readonly Dictionary<string, DockPaneDefinition> _definitions = new(StringComparer.OrdinalIgnoreCase);

    public WorkspaceService(
        IServiceProvider serviceProvider,
        IPluginManager pluginManager,
        IEnumerable<IDockContributor> dockContributors,
        INavigationService navigationService,
        ILanguageService languageService,
        ILogger<WorkspaceService>? logger = null)
    {
        _serviceProvider = serviceProvider;
        _pluginManager = pluginManager;
        _dockContributors = dockContributors;
        _navigationService = navigationService;
        _languageService = languageService;
        _logger = logger;

        Workspace = new DockWorkspaceViewModel("Main");
        Workspace.ActiveDocumentChanged += (_, _) => OnPropertyChanged(nameof(ActiveDocumentTitle));
    }

    public DockWorkspaceViewModel Workspace { get; }

    public IReadOnlyList<PaneViewModel> Panes => Workspace.Panes;

    public string LayoutFilePath => Workspace.LayoutFilePath;

    public string ActiveDocumentTitle => Workspace.ActiveDocument?.Title ?? string.Empty;

    /// <summary>属性变化通知（供绑定状态栏使用）。</summary>
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(string name)
        => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));

    public void Initialize(string? layoutDirectory = null)
    {
        var configuration = _serviceProvider.GetService<IConfiguration>();

        var dir = layoutDirectory ?? configuration?["App:LayoutDirectory"];
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "WhTechGP", "DockLayout");
        }

        // 布局自动保存/恢复开关（默认均开启）
        Workspace.AutoRestoreLayout = !string.Equals(configuration?["App:AutoRestoreLayout"], "false", StringComparison.OrdinalIgnoreCase);
        Workspace.AutoSaveLayout = !string.Equals(configuration?["App:AutoSaveLayout"], "false", StringComparison.OrdinalIgnoreCase);

        if (!Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        Workspace.LayoutFilePath = Path.Combine(dir, $"{Workspace.WorkspaceName}.layout.xml");
        RegisterPluginPanes();
    }

    public void RegisterPluginPanes()
    {
        foreach (var contributor in _dockContributors)
        {
            var pluginId = contributor is IPlugin plugin ? plugin.Id : null;
            if (pluginId is not null && !_pluginManager.IsEnabled(pluginId)) continue;

            foreach (var definition in contributor.GetDockPanes())
            {
                definition.PluginId ??= pluginId;
                Register(definition, open: definition.Kind == DockPaneKind.Anchorable && definition.AutoShow);
            }
        }

        _logger?.LogInformation("工作区已注册停靠面板定义 {Count} 个：{Keys}",
            _definitions.Count, string.Join(", ", _definitions.Keys));
    }

    public void RemovePluginPanes(string pluginId)
    {
        Workspace.ClosePanesOfPlugin(pluginId);
        foreach (var key in _definitions
                     .Where(kv => string.Equals(kv.Value.PluginId, pluginId, StringComparison.OrdinalIgnoreCase))
                     .Select(kv => kv.Key)
                     .ToList())
        {
            _definitions.Remove(key);
        }
    }

    /// <summary>
    /// 该菜单项对应的页面/面板是否已经打开。
    /// 「pane-group:」只要组内任一成员在就是已打开；「pane:」查具体 Key；其余按 WpfTypeName 查文档页。
    /// </summary>
    public bool IsMenuPageOpen(NavigationItem item)
    {
        if (item is null || string.IsNullOrWhiteSpace(item.WpfTypeName)) return false;

        if (item.WpfTypeName!.StartsWith(PaneGroupPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var group = item.WpfTypeName[PaneGroupPrefix.Length..];
            return _definitions.Values
                .Where(d => string.Equals(d.GroupName, group, StringComparison.OrdinalIgnoreCase))
                .Any(d => Workspace.FindPane(d.Key) is { IsClosed: false });
        }

        // FindPane 查的是全量 Panes 集合；关闭标签只把面板标记 IsClosed，它仍留在集合里。
        // 不排除已关闭的面板，「关掉后再点左侧菜单」就会被误判为已打开而毫无反应。
        if (item.WpfTypeName!.StartsWith(PaneKeyPrefix, StringComparison.OrdinalIgnoreCase))
            return Workspace.FindPane(item.WpfTypeName[PaneKeyPrefix.Length..]) is { IsClosed: false };

        return Workspace.FindPane(item.WpfTypeName) is { IsClosed: false };
    }

    public PaneViewModel? OpenMenuPage(NavigationItem item, bool allowMultiple = false)
    {
        if (string.IsNullOrWhiteSpace(item.WpfTypeName)) return null;

        // 「pane-group:<组名>」约定：一次打开该组下全部已注册面板，拼出「一屏多区」工作台
        //（如视觉工作台：左工具箱+流程树、中图像+主界面、底日志+数据+模块输出+设备状态）。
        if (item.WpfTypeName!.StartsWith(PaneGroupPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var group = item.WpfTypeName[PaneGroupPrefix.Length..];
            var members = _definitions.Values
                .Where(d => string.Equals(d.GroupName, group, StringComparison.OrdinalIgnoreCase))
                .OrderBy(d => d.Sort)
                .ToList();
            _logger?.LogInformation("pane-group 导航 {Group}：成员面板 {Count} 个（{Keys}）",
                group, members.Count, string.Join(", ", members.Select(d => d.Key)));
            PaneViewModel? first = null;
            foreach (var def in members)
            {
                PaneViewModel? opened;
                var existingPane = Workspace.FindPane(def.Key);
                if (existingPane is not null)
                {
                    Workspace.Activate(existingPane);
                    opened = existingPane;
                }
                else
                {
                    opened = OpenPane(def);
                }
                first ??= opened;
            }

            // 面板组：各成员保留自己的标题（工具箱/流程树/图像/日志…），
            // 不用菜单名「视觉工作台」覆盖第一个成员，否则工具箱会错显成工作台。
            return first;
        }

        // 「pane:<面板Key>」约定：菜单项激活一个插件已通过 GetDockPanes 注册的停靠面板
        //（内容工厂单例，不重复创建）。典型用途：视觉插件把 9 分屏图像窗口 / 运行界面
        // 注册为文档面板，再由菜单打开。
        if (item.WpfTypeName!.StartsWith(PaneKeyPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var paneKey = item.WpfTypeName[PaneKeyPrefix.Length..];
            var existing = Workspace.FindPane(paneKey);
            _logger?.LogInformation("pane 导航 {Key}：已打开面板={HasOpened}，定义已注册={HasDefinition}",
                paneKey, existing is not null, _definitions.ContainsKey(paneKey));
            if (existing is not null)
            {
                Workspace.Activate(existing);
                return existing;
            }

            if (_definitions.TryGetValue(paneKey, out var registeredDefinition))
            {
                var opened = OpenPane(registeredDefinition);
                // 用菜单显示名覆盖面板标题（定义里的 Title 是静态的，菜单名带本地化）
                if (opened is not null && !string.IsNullOrWhiteSpace(item.DisplayName))
                    opened.Title = item.DisplayName;
                return opened;
            }

            return null;
        }

        var contentId = item.WpfTypeName!;

        if (!allowMultiple)
        {
            var existing = Workspace.FindPane(contentId);
            if (existing is not null)
            {
                Workspace.LoadPane(existing);
                Workspace.Activate(existing);
                return existing;
            }
        }
        else
        {
            contentId = $"{item.WpfTypeName}#{Guid.NewGuid():N}";
        }

        var definition = new DockPaneDefinition
        {
            Key = contentId,
            Title = item.DisplayName,
            TitleEn = item.NameEn,
            // 语言切换后标签页标题要靠资源键重新解析，否则永远停在打开时的语言
            TitleKey = item.ResourceKey,
            WpfTypeName = item.WpfTypeName,
            Icon = item.Icon,
            Kind = DockPaneKind.Document,
            CanClose = true,
            AllowMultiple = allowMultiple,
        };

        return OpenPane(definition);
    }

    public PaneViewModel? OpenPane(DockPaneDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(definition.Key))
            definition.Key = definition.WpfTypeName ?? Guid.NewGuid().ToString("N");

        _definitions[definition.Key] = definition;

        var existing = Workspace.FindPane(definition.Key);
        if (existing is not null && !definition.AllowMultiple)
        {
            Workspace.Activate(existing);
            return existing;
        }

        var content = CreateContent(definition);
        if (content is null)
        {
            // 内容无法创建时也提供占位面板，便于排查插件视图类型问题
            content = new System.Windows.Controls.TextBlock
            {
                Text = $"无法创建面板内容：{definition.WpfTypeName ?? definition.Key}",
                Margin = new Thickness(16),
            };
        }

        PaneViewModel pane = definition.Kind == DockPaneKind.Document
            ? new DocumentPaneViewModel(definition.Key, definition.Title)
            : new AnchorablePaneViewModel(definition.Key, definition.Title);

        pane.TitleToolTip = definition.WpfTypeName;
        pane.IconKind = definition.Icon;
        pane.CanClose = definition.CanClose;
        pane.Side = definition.Side;
        pane.PluginId = definition.PluginId;
        pane.Content = content;
        pane.Tag = definition;
        pane.TitleKey = definition.TitleKey;

        Workspace.LoadPane(pane);

        // 关键：LoadPane 只把面板加入集合，不会把它切为「当前页」。
        // 少了这一步，点菜单打开的新页面虽然出现在标签栏，但焦点仍停在原页面上
        //（用户看到的现象就是「新页面不是当前页面」）。
        Workspace.Activate(pane);

        return pane;
    }

    /// <summary>注册面板定义（不立即打开文档型面板）。</summary>
    private void Register(DockPaneDefinition definition, bool open)
    {
        if (string.IsNullOrWhiteSpace(definition.Key))
            definition.Key = definition.WpfTypeName ?? Guid.NewGuid().ToString("N");

        _definitions[definition.Key] = definition;

        if (!open) return;
        if (Workspace.FindPane(definition.Key) is not null) return;

        OpenPane(definition);
    }

    private object? CreateContent(DockPaneDefinition definition)
    {
        if (definition.ContentFactory is not null)
        {
            try
            {
                return definition.ContentFactory();
            }
            catch
            {
                return null;
            }
        }

        if (string.IsNullOrWhiteSpace(definition.WpfTypeName)) return null;

        var type = _navigationService.ResolveType(definition.WpfTypeName!);
        if (type is null) return null;

        try
        {
            var instance = _serviceProvider.GetService(type)
                           ?? ActivatorUtilities.CreateInstance(_serviceProvider, type);

            // 停靠面板同样走约定绑定，且必须跨程序集解析 ViewModel
            if (instance is FrameworkElement element)
                _navigationService.BindViewModel(element, type);

            return instance;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "创建面板内容失败：{Type}", definition.WpfTypeName);
            return null;
        }
    }

    public void ClosePane(string key) => Workspace.FindPane(key)?.Close();

    public void CloseAllDocuments() => Workspace.CloseAllDocuments();

    public bool SaveLayout() => Workspace.SaveLayout();

    public bool LoadLayout() => Workspace.LoadLayout();

    public bool ResetLayout() => Workspace.ResetLayout();

    public void LocalizePanes()
    {
        foreach (var pane in Workspace.Panes)
        {
            if (string.IsNullOrWhiteSpace(pane.TitleKey)) continue;

            var localized = _languageService.GetStringOrNull(pane.TitleKey!);
            if (!string.IsNullOrEmpty(localized))
                pane.Title = localized!;
        }
    }
}
