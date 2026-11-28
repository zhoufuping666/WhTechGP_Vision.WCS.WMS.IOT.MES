using System.IO;
using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Models;
using WhTechGP.Application.Plugins;
using WhTechGP.Application.Services;
using WhTechGP.Core.Simulation;
using WhTechGP.Docking;
using WhTechGP.Docking.ViewModels;

namespace WhTechGP.Application.ViewModels;

/// <summary>
/// 主窗口 ViewModel：可折叠抽屉菜单 + 菜单搜索 + AvalonDock 工作区
/// + 主题/语言/字号 + 状态栏。
/// <para>
/// 实现了 <see cref="IDisposable"/>：定时器与语言变更事件都持有 VM 引用，
/// 不解除订阅会导致主窗口关闭后整棵对象图无法回收——长期运行的客户端会稳定涨内存。
/// </para>
/// </summary>
public partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly IAuthService _authService;
    private readonly IMenuService _menuService;
    private readonly INavigationService _navigationService;
    private readonly IMenuActionRegistry _menuActions;
    private readonly IThemeService _themeService;
    private readonly ILanguageService _languageService;
    private readonly IWorkspaceService _workspaceService;
    private readonly IPluginManager _pluginManager;
    private readonly IHealthCheckService _healthCheckService;
    private readonly IAlarmService _alarmService;
    private readonly IJobScheduler _jobScheduler;
    private readonly INotificationService _notificationService;
    private readonly IPreferenceService _preferences;
    private readonly IBrandingService _branding;
    private readonly ISimulationService _simulation;

    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _statusTimer;

    private readonly List<NavigationItem> _allMenuItems = new();

    /// <summary>
    /// 菜单树的真实根节点（数据库菜单 + 插件贡献菜单合并后的结果）。
    /// <see cref="MenuItems"/> 是它经过 <see cref="MenuModuleProjection"/> 投影后的两个大模块，
    /// 这里保留原始根节点，便于插件热重载后重建投影。
    /// </summary>
    private readonly List<NavigationItem> _menuRoots = new();
    private bool _workspaceInitialized;
    private bool _disposed;

    public ObservableCollection<NavigationItem> MenuItems { get; } = new();

    /// <summary>
    /// 左侧侧边栏当前展示的菜单：即顶栏所选大模块的子项
    /// （模块本身是叶子页时就是它自己）。与文档「顶部栏 + 左侧多级侧边栏菜单」一一对应。
    /// <para>
    /// 注意：顶栏只有「系统管理」「WCS系统」两个大模块，所以这里拿到的是
    /// 二级分组（如「仓库信息」）与一级页面（如「站台监控」）的混合列表——
    /// WCS 系统的三级页面（如「仓库信息 / 仓库设置」）仍由二级分组自身展开，
    /// 侧栏的两级显示因此原样保留。
    /// </para>
    /// </summary>
    public ObservableCollection<NavigationItem> SidebarItems { get; } = new();

    /// <summary>
    /// 顶栏大功能模块的<b>完整</b>列表，由 <see cref="MenuModuleProjection"/> 把菜单根节点投影而来，
    /// 数量随插件增减（当前 14 个）。它是唯一的事实来源：命令面板、自检、语言切换都读它。
    /// <para>
    /// 顶栏上<b>实际显示</b>的是 <see cref="VisibleModuleItems"/>（本列表的一个前缀），
    /// 排不下的落到 <see cref="OverflowModuleItems"/> 走「⋯」下拉。
    /// </para>
    /// </summary>
    public ObservableCollection<NavigationItem> ModuleItems { get; } = new();

    /// <summary>
    /// 顶栏横向<b>真正排得下</b>的那一段大模块。
    /// <para>
    /// 排得下几个取决于窗口宽度、字号与当前语言（模块名长度随语言变），
    /// 这些全是视图层信息，ViewModel 猜不准也不要猜——
    /// 由 <c>MainWindow.ReflowTopModules</c> 按实测渲染宽度回调 <see cref="ApplyModuleOverflowSplit"/> 决定。
    /// </para>
    /// </summary>
    public ObservableCollection<NavigationItem> VisibleModuleItems { get; } = new();

    /// <summary>
    /// 顶栏排不下、收进「⋯」下拉的大模块。
    /// 下拉里只放这些，顶栏已经看得见的模块不再重复出现，省得同一项两处可选。
    /// </summary>
    public ObservableCollection<NavigationItem> OverflowModuleItems { get; } = new();

    /// <summary>TagsView（顶部标签页）数据源：当前已打开的全部文档页。</summary>
    public ObservableCollection<PaneViewModel> OpenDocuments => Workspace.Documents;

    /// <summary>
    /// 侧栏折叠（图标条）模式下渲染的扁平菜单项：
    /// 只含**当前大模块**下可点击的叶子页，按原有的分组顺序排列，组与组之间插入一条分隔符。
    /// <para>
    /// 之所以不复用 <see cref="MenuItems"/> 树：TreeView 的层级缩进 + 父节点展开箭头
    /// 在 68px 宽的图标条里会把图标挤出可视区（表现为「图标不显示」），
    /// 扁平行渲染才能保证图标完整可见。
    /// </para>
    /// <para>
    /// 之所以只列当前模块：折叠态只是展开态侧栏的另一种画法，两者应当同源同内容。
    /// 之前把全平台 50+ 个叶子一次性摊开，顶栏切模块时图标条纹丝不动，看着像没生效。
    /// </para>
    /// </summary>
    public ObservableCollection<NavigationItem> CollapsedMenuItems { get; } = new();

    /// <summary>命令面板（Ctrl+K）候选：全部叶子菜单。</summary>
    public ObservableCollection<NavigationItem> CommandItems { get; } = new();

    /// <summary>停靠工作区。</summary>
    public DockWorkspaceViewModel Workspace => _workspaceService.Workspace;

    /// <summary>视图菜单数据源。</summary>
    public IReadOnlyList<PaneViewModel> ViewPanes => _workspaceService.Panes;

    public IReadOnlyList<ThemeDefinition> Themes => _themeService.Themes;

    public IReadOnlyList<LanguageDefinition> Languages => _languageService.SupportedLanguages;

    [ObservableProperty] private ThemeDefinition? _selectedTheme;
    [ObservableProperty] private LanguageDefinition? _selectedLanguage;
    [ObservableProperty] private string _windowTitle = "";

    /// <summary>品牌 Logo 图标键（PackIconKind 名称）。</summary>
    public string LogoIconKind => _branding.LogoIconKind;

    /// <summary>品牌 Logo 渐变画刷。</summary>
    public System.Windows.Media.Brush LogoBrush => _branding.CreateLogoBrush();

    /// <summary>品牌产品名：配置覆盖优先，留空则跟随语言资源 AppTitle。</summary>
    public string BrandName => string.IsNullOrWhiteSpace(_branding.ProductName)
        ? L("AppTitle")
        : _branding.ProductName!;

    [ObservableProperty] private string _currentUserDisplay = "";
    [ObservableProperty] private string _currentRoleDisplay = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private string _clockText = "";
    [ObservableProperty] private string _pluginSummary = "";
    [ObservableProperty] private NavigationItem? _selectedMenuItem;

    /// <summary>
    /// 顶栏当前选中的一级模块。变更时重建左侧侧边栏的菜单集合。
    /// </summary>
    [ObservableProperty] private NavigationItem? _selectedModule;

    /// <summary>系统健康摘要（状态栏）。</summary>
    [ObservableProperty] private string _healthText = "";

    /// <summary>取本地化文本（ViewModel 里没法写 {lex:Loc}，统一走语言服务）。</summary>
    private string L(string key) => _languageService.GetString(key);

    [ObservableProperty] private long _activeAlarmCount;
    [ObservableProperty] private int _runningJobCount;
    [ObservableProperty] private bool _isDatabaseHealthy = true;

    /// <summary>全局仿真开关状态（状态栏常驻警示 + 偏好设置按钮）。</summary>
    [ObservableProperty] private bool _isSimulationMode;

    /// <summary>状态栏仿真标识文案。</summary>
    public string SimulationBadgeText => IsSimulationMode ? L("Main.SimulationOn") : L("Main.SimulationOff");

    /// <summary>偏好设置里按钮的文案（开→关，关→开）。</summary>
    public string SimulationToggleText => IsSimulationMode ? L("Main.SimulationDisable") : L("Main.SimulationEnable");

    /// <summary>仿真开关提示：说清代价，避免被当成普通主题开关。</summary>
    public string SimulationHint => L("Main.SimulationHint");

    partial void OnIsSimulationModeChanged(bool value)
    {
        OnPropertyChanged(nameof(SimulationBadgeText));
        OnPropertyChanged(nameof(SimulationToggleText));
    }

    // —— 布局 / 外观 ——
    [ObservableProperty] private bool _isSidebarCollapsed;

    [ObservableProperty] private double _sidebarWidth = 240;

    /// <summary>
    /// 侧栏展开态允许的最小宽度。低于此值，WCS/WMS/MES 的 6 字菜单项
    /// （如「物料产品管理」「采购入库单」）就连省略号都挤不下，只能被迫截断。
    /// </summary>
    public const double MinSidebarWidth = 200;

    /// <summary>侧栏实际列宽（折叠时收窄为图标条）。</summary>
    public double SidebarColumnWidth => IsSidebarCollapsed ? 68 : SidebarWidth;

    /// <summary>菜单搜索关键字。</summary>
    [ObservableProperty] private string _menuSearchText = "";

    /// <summary>命令面板是否打开。</summary>
    [ObservableProperty] private bool _isCommandPaletteOpen;

    /// <summary>命令面板输入。</summary>
    [ObservableProperty] private string _commandSearchText = "";

    /// <summary>命令面板选中项索引。</summary>
    [ObservableProperty] private int _commandSelectedIndex;

    /// <summary>当前字号（1.0 = 标准）。</summary>
    [ObservableProperty] private double _fontScale = 1.0;

    /// <summary>当前是否为深色模式。</summary>
    [ObservableProperty] private bool _isDarkMode;

    /// <summary>面包屑（当前页面路径）。</summary>
    [ObservableProperty] private string _breadcrumb = "";

    public MainViewModel(
        IAuthService authService,
        IMenuService menuService,
        INavigationService navigationService,
        IThemeService themeService,
        ILanguageService languageService,
        IWorkspaceService workspaceService,
        IPluginManager pluginManager,
        IHealthCheckService healthCheckService,
        IAlarmService alarmService,
        IJobScheduler jobScheduler,
        INotificationService notificationService,
        IPreferenceService preferences,
        IBrandingService branding,
        ISimulationService simulation,
        IMenuActionRegistry menuActions)
    {
        _authService = authService;
        _menuService = menuService;
        _navigationService = navigationService;
        _themeService = themeService;
        _languageService = languageService;
        _workspaceService = workspaceService;
        _pluginManager = pluginManager;
        _healthCheckService = healthCheckService;
        _alarmService = alarmService;
        _jobScheduler = jobScheduler;
        _notificationService = notificationService;
        _preferences = preferences;
        _branding = branding;
        _simulation = simulation;
        _menuActions = menuActions;

        // 仿真状态在 App 启动早期已恢复；这里只读当前值，不再触发加载
        _isSimulationMode = simulation.IsEnabled;

        _selectedTheme = _themeService.CurrentTheme;
        _selectedLanguage = _languageService.CurrentLanguage;
        _fontScale = _themeService.FontScale;
        _isDarkMode = _themeService.CurrentTheme.IsDark;

        // 初始文案按当前语言解析（语言切换后由 OnLanguageChanged 再刷新一次）
        _windowTitle = L("AppTitle");
        _statusMessage = L("StatusReady");
        _healthText = L("Main.StatusChecking");

        // 布局偏好：侧栏折叠与宽度
        _isSidebarCollapsed = preferences.Get(PreferenceKeys.SidebarCollapsed, false);
        _sidebarWidth = preferences.Get(PreferenceKeys.SidebarWidth, 240d);
        // 下限 200：侧栏内要显示「物料产品管理」这类 6 字菜单项。
        // 展开态竖滚动条还要吃掉约 17px，200 以下就只剩 ~88px 可写字距，
        // 6 字标签会被压到必须省略（160 时连 5 字都勉强）。
        if (_sidebarWidth < MinSidebarWidth) _sidebarWidth = 240;

        Workspace.ActiveDocumentChanged += (_, _) =>
        {
            StatusMessage = string.IsNullOrWhiteSpace(Workspace.ActiveDocument?.Title)
                ? L("StatusReady")
                : string.Format(L("Main.CurrentPage"), Workspace.ActiveDocument?.Title);
            OnPropertyChanged(nameof(ActiveDocumentTitle));

            // 标签页/相邻页切换后把侧栏高亮拉回当前页（详见方法注释）。
            SyncMenuSelectionToActiveDocument();
        };

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => ClockText = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        _clockTimer.Start();
        ClockText = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _statusTimer.Tick += async (_, _) => await RefreshSystemStatusAsync();
        _statusTimer.Start();

        _notificationService.Published += OnNotificationPublished;
        _alarmService.ActiveCountChanged += OnActiveAlarmCountChanged;

        // 语言切换后菜单名需要重新解析（菜单名可能来自资源键）
        _languageService.LanguageChanged += OnLanguageChanged;

        // 外观可能被别处改掉（启动时 Restore 恢复上次主题、插件换肤、自检遍历 10 套主题），
        // 外观改了「偏好设置」里的选中项就必须跟着走，否则浮层显示的是一套、
        // 界面实际是另一套——用户只会认为换肤坏了。自检有对应断言钉住这一点。
        _themeService.ThemeChanged += (_, _) => SyncSelectedTheme();

        // 仿真开关可能被插件/服务切换，状态栏与按钮文案跟随
        _simulation.Changed += OnSimulationChanged;

        _ = RefreshSystemStatusAsync();
    }

    /// <summary>顶栏头像文字：取当前用户显示名的首字符（中英文都成立）。</summary>
    public string UserInitials
        => string.IsNullOrWhiteSpace(CurrentUserDisplay) ? "?" : CurrentUserDisplay.Trim()[..1].ToUpperInvariant();

    partial void OnCurrentUserDisplayChanged(string value) => OnPropertyChanged(nameof(UserInitials));

    public string ActiveDocumentTitle => Workspace.ActiveDocument?.Title ?? string.Empty;

    // ---------------------------------------------------------------- 初始化

    public async Task InitializeAsync()
    {
        var user = _authService.Session.CurrentUser;
        if (user is null) return;

        CurrentUserDisplay = string.IsNullOrWhiteSpace(user.DisplayName) ? user.UserName : user.DisplayName;
        CurrentRoleDisplay = string.Join(", ", _authService.Session.Roles.Select(r => LocalizeRoleName(r.RoleCode, r.RoleName)));
        WindowTitle = string.Format(L("Main.WindowTitle"), CurrentUserDisplay);

        PluginSummary = string.Format(L("Main.PluginSummary"),
            _pluginManager.Plugins.Count(p => p.State == PluginState.Loaded),
            _pluginManager.Plugins.Count);

        if (!_workspaceInitialized)
        {
            _workspaceService.Initialize();
            _workspaceInitialized = true;
        }

        var tree = await _menuService.BuildMenuTreeAsync(user.Id);

        _allMenuItems.Clear();
        Flatten(tree, _allMenuItems);

        ApplyMenuFilter();

        // 真实根节点留档，顶栏的两个大模块由它投影而来
        _menuRoots.Clear();
        _menuRoots.AddRange(tree);

        RebuildModuleItems();

        RebuildCommandItems();

        // SelectInitialPage 会设定 SelectedModule，顺带重建折叠态图标条，
        // 所以放在它之前不用单独再调一次 RebuildCollapsedMenuItems
        SelectInitialPage();
    }

    /// <summary>
    /// 顶栏大功能模块。把菜单根节点按 <see cref="MenuModuleProjection"/> 归入两个大模块：
    /// 系统管理 / WCS系统。
    /// <para>
    /// 顶栏不再平铺全部菜单根（原先有 13 个，横向还会被挤到「⋯」浮层里），
    /// 改用「两个大模块 + 左侧侧栏跟随切换」的两级导航，与设计文档一致。
    /// </para>
    /// </summary>
    private void RebuildModuleItems()
    {
        // 按模块定义建立大模块节点，并按资源键索引，便于把菜单根归入对应模块
        var modules = new List<NavigationItem>();
        var byKey = new Dictionary<string, NavigationItem>(StringComparer.OrdinalIgnoreCase);

        foreach (var def in MenuModuleProjection.GetModuleDefinitions())
        {
            var module = CreateModuleNode(def.ResourceKey, def.Name, def.NameEn, def.Icon, def.Sort);
            modules.Add(module);
            byKey[def.ResourceKey] = module;
        }

        foreach (var root in _menuRoots)
        {
            var moduleKey = MenuModuleProjection.GetModuleResourceKey(root);
            // 平台化后顶栏只有一个「系统管理」模块：未识别根节点一律兜底到它，
            // 不再用 modules[1]（原 WCS 槽位，已不存在，会越界）。
            var module = byKey.TryGetValue(moduleKey, out var m) ? m : modules[0];

            // 纯容器根（系统管理 / 日志管理）不单独占一格，直接把子项摊到模块下
            if (MenuModuleProjection.IsInlineContainer(root))
            {
                foreach (var child in root.Children) module.Children.Add(child);
                continue;
            }

            module.Children.Add(root);
        }

        // 两级菜单默认展开：大模块的「分组 → 页面」两级结构一眼可见
        foreach (var module in modules)
        {
            module.IsExpanded = true;
            foreach (var child in module.Children.Where(c => c.Children.Count > 0))
                child.IsExpanded = true;
        }

        MenuItems.Clear();
        foreach (var module in modules) MenuItems.Add(module);

        // 投影出来的模块是新建的实例，不在 MenuService 的菜单树里，
        // 必须补一次本地化：模块名来自资源键（语言一键切换时要跟着变）。
        _menuService.Localize(MenuItems);

        ModuleItems.Clear();
        foreach (var module in MenuItems) ModuleItems.Add(module);

        // 重建后视图层还没量过宽度：先全部当作「排得下」，免得首帧就有模块凭空消失。
        // 首次布局完成时 MainWindow 会立刻按真实宽度重算并回填。
        ApplyModuleOverflowSplit(ModuleItems.Count);

        // 插件热重载 / 语言切换后重建投影时，尽量保持用户当前所在的大模块
        var keep = SelectedModule is null
            ? null
            : ModuleItems.FirstOrDefault(m => string.Equals(m.ResourceKey, SelectedModule.ResourceKey, StringComparison.Ordinal));

        SelectedModule = keep ?? ModuleItems[0];
    }

    /// <summary>
    /// 造一个大模块节点。它是<b>导航容器</b>（无 WpfTypeName），
    /// 显示名走资源键，因此语言一键切换时模块名跟着变。
    /// </summary>
    private static NavigationItem CreateModuleNode(string resourceKey, string name, string nameEn, string icon, int sort)
        => new()
        {
            Id = 0,
            ParentId = 0,
            Name = name,
            NameEn = nameEn,
            ResourceKey = resourceKey,
            WpfTypeName = null,
            Icon = icon,
            Sort = sort,
            IsVisible = true,
        };

    /// <summary>
    /// 顶栏「⋯」溢出入口是否出现。
    /// <para>
    /// 早先按「模块数 &gt; 5」猜：模块涨到 14 个后判定虽然是真，按钮却排在横向
    /// <c>StackPanel</c> 的末尾——那个面板给子元素无限宽度，模块列表按全部模块撑到最宽，
    /// 于是按钮被顶到可视区之外，等于没有溢出入口，后面的模块也一起无从点起。
    /// 现在改由「实际有没有排不下的模块」决定，与数量无关。
    /// </para>
    /// </summary>
    public bool IsModuleOverflowVisible => OverflowModuleItems.Count > 0;

    /// <summary>
    /// 由视图层按实测宽度回填顶栏模块的「显示 / 溢出」分配：
    /// 前 <paramref name="visibleCount"/> 个留在顶栏，其余进「⋯」下拉。
    /// <para>
    /// 当前选中的模块会被<b>钉在顶栏</b>（必要时顶掉顶栏最后一格）：
    /// 顶栏的 ListBox 一旦发现自己的选中项从 Items 里消失，就会把 SelectedItem 置空，
    /// 而它是 TwoWay 绑定的——SelectedModule 被写成 null 后左侧整片菜单会跟着空掉。
    /// 顺带也保证了「当前所在模块」永远看得见、有高亮。
    /// </para>
    /// </summary>
    /// <param name="visibleCount">顶栏放得下的模块个数（会被夹到 [1, 模块总数]）。</param>
    public void ApplyModuleOverflowSplit(int visibleCount)
    {
        var total = ModuleItems.Count;
        if (total == 0)
        {
            if (VisibleModuleItems.Count > 0) VisibleModuleItems.Clear();
            if (OverflowModuleItems.Count > 0) OverflowModuleItems.Clear();
            OnPropertyChanged(nameof(IsModuleOverflowVisible));
            return;
        }

        // 至少留一个在顶栏：窗口再窄也不该出现「一个模块都看不到」的顶栏
        var count = Math.Clamp(visibleCount, 1, total);

        var selectedIndex = SelectedModule is null ? -1 : ModuleItems.IndexOf(SelectedModule);
        var pinSelected = selectedIndex >= count;

        var shown = new bool[total];
        for (var i = 0; i < count; i++) shown[i] = true;
        if (pinSelected)
        {
            // 顶掉顶栏最后一格而不是多占一格：否则顶栏会多出半格被裁掉，
            // 看着像又坏了。顶栏总格数保持不变。
            shown[count - 1] = false;
            shown[selectedIndex] = true;
        }

        // 结果没变就直接返回。SizeChanged 在拖拽窗口时会连续触发，
        // 每次都清空重建 ObservableCollection 会让顶栏闪烁并反复触发布局。
        if (IsSameSplit(shown)) return;

        // 重建集合的瞬间，顶栏 ListBox 会短暂发现「选中项不在 Items 里」而把自己的
        // SelectedItem 置空——它是 TwoWay 绑定的，SelectedModule 随即被写成 null，
        // 左侧侧边栏会跟着被清空。这里先记下选中项，重建完立刻写回。
        // （清空与写回在同一个同步块内完成，中间不会渲染，所以看不到闪动。）
        var previous = SelectedModule;

        VisibleModuleItems.Clear();
        OverflowModuleItems.Clear();
        for (var i = 0; i < total; i++)
        {
            if (shown[i]) VisibleModuleItems.Add(ModuleItems[i]);
            else OverflowModuleItems.Add(ModuleItems[i]);
        }

        if (previous is not null && !ReferenceEquals(SelectedModule, previous))
            SelectedModule = previous;

        OnPropertyChanged(nameof(IsModuleOverflowVisible));
    }

    /// <summary>当前两个集合是否已经就是 <paramref name="shown"/> 描述的分配（逐实例比对）。</summary>
    private bool IsSameSplit(bool[] shown)
    {
        if (VisibleModuleItems.Count + OverflowModuleItems.Count != shown.Length) return false;

        var vi = 0;
        var oi = 0;
        for (var i = 0; i < shown.Length; i++)
        {
            if (shown[i])
            {
                if (vi >= VisibleModuleItems.Count
                    || !ReferenceEquals(VisibleModuleItems[vi], ModuleItems[i]))
                {
                    return false;
                }

                vi++;
            }
            else
            {
                if (oi >= OverflowModuleItems.Count
                    || !ReferenceEquals(OverflowModuleItems[oi], ModuleItems[i]))
                {
                    return false;
                }

                oi++;
            }
        }

        return true;
    }

    /// <summary>
    /// 选中大模块后，左侧侧边栏切换为该模块的子项，折叠态图标条同步重建。
    /// </summary>
    partial void OnSelectedModuleChanged(NavigationItem? value)
    {
        SidebarItems.Clear();

        if (value is not null)
        {
            if (value.Children.Count == 0)
            {
                SidebarItems.Add(value);
            }
            else
            {
                value.IsExpanded = true;
                foreach (var child in value.Children) SidebarItems.Add(child);
            }
        }

        RebuildCollapsedMenuItems();

        // 切到大模块时默认落到该模块的第一个页面：
        // 例如点开「机器视觉」直接进「视觉工作台」，不用再点一次左侧菜单。
        // 启动时的初始定位由 SelectInitialPage 负责，那里会临时关掉这段（避免开机就跳进业务页）。
        if (!_suppressModuleAutoOpen) AutoOpenModuleFirstPage(value);
    }

    /// <summary>启动定位期间临时关闭「切模块自动开首页」，避免开机直接跳进首个业务页。</summary>
    private bool _suppressModuleAutoOpen;

    /// <summary>
    /// 「活动页 → 侧栏高亮」反向同步正在写 <see cref="SelectedMenuItem"/>。
    /// 置位时 <see cref="OnSelectedMenuItemChanged"/> 只改高亮、不再打开页面——
    /// 目标页本来就是当前活动页，重复 Open 会再 Activate 一轮并和 ActiveDocumentChanged 互相触发。
    /// </summary>
    private bool _syncingMenuFromDocument;

    /// <summary>
    /// 打开该模块的第一个可点击页面（已打开则不重复抢占标签）。
    /// <para>
    /// 只对「插件贡献的首屏」生效（WpfTypeName 为 <c>pane:</c> / <c>pane-group:</c> 约定），
    /// 目前就是「机器视觉 → 视觉工作台」。普通 CRUD 模块保持原样：切模块只换左侧菜单，
    /// 不强行把用户正在看的页面顶掉。
    /// </para>
    /// </summary>
    private void AutoOpenModuleFirstPage(NavigationItem? module)
    {
        if (module is null) return;

        var first = module.IsLeaf ? module : FindFirstLeaf(module.Children);
        if (first is null || first.IsGroup) return;
        if (_menuActions.IsActionKey(first.WpfTypeName)) return;

        var typeName = first.WpfTypeName;
        var isPluginScreen = typeName is not null
                             && (typeName.StartsWith(WorkspaceService.PaneGroupPrefix, StringComparison.OrdinalIgnoreCase)
                                 || typeName.StartsWith(WorkspaceService.PaneKeyPrefix, StringComparison.OrdinalIgnoreCase));
        if (!isPluginScreen) return;
        if (_workspaceService.IsMenuPageOpen(first)) return;

        SelectMenuItem(first);
    }

    /// <summary>
    /// 启动时定位到第一个可打开的页面：优先「首页」，
    /// 没有则取第一个分组下的第一个叶子——保证进主界面时内容区不是空白。
    /// <para>
    /// 之所以按资源键点名找首页：菜单根节点被投影成两个大模块后，
    /// 「首页」不再是一级根，若照旧取「第一个叶子」会落到「用户管理」，
    /// 启动页就从首页变成了用户管理。
    /// </para>
    /// </summary>
    private void SelectInitialPage()
    {
        var target = FindByResourceKey(MenuItems, "Menu.Home")
                     ?? FindByResourceKey(MenuItems, "Menu.Wcs.Home")
                     ?? MenuItems.FirstOrDefault(i => i.IsLeaf)
                     ?? FindFirstLeaf(MenuItems);

        if (target is null) return;

        // 这里会写 SelectedModule，顺手触发「切模块自动开首页」；
        // 启动定位必须自己掌握打开哪一页（首页），所以临时关掉。
        _suppressModuleAutoOpen = true;
        try
        {
            SelectedModule = FindTopLevelAncestor(target) ?? target;
            SetMenuSelection(MenuItems, target);
            SelectedMenuItem = target;
        }
        finally
        {
            _suppressModuleAutoOpen = false;
        }
    }

    /// <summary>按资源键在树里找节点（深度优先，命中即返回）。</summary>
    private static NavigationItem? FindByResourceKey(IEnumerable<NavigationItem> items, string resourceKey)
    {
        foreach (var item in items)
        {
            if (string.Equals(item.ResourceKey, resourceKey, StringComparison.OrdinalIgnoreCase))
                return item;

            var hit = FindByResourceKey(item.Children, resourceKey);
            if (hit is not null) return hit;
        }

        return null;
    }

    private static NavigationItem? FindFirstLeaf(IEnumerable<NavigationItem> items)
    {
        foreach (var item in items)
        {
            if (item.IsLeaf) return item;

            var hit = FindFirstLeaf(item.Children);
            if (hit is not null) return hit;
        }

        return null;
    }

    /// <summary>找到目标项所在的顶栏模块（根节点）。</summary>
    private NavigationItem? FindTopLevelAncestor(NavigationItem target)
    {
        foreach (var root in MenuItems)
        {
            if (ReferenceEquals(root, target)) return root;
            if (Contains(root, target)) return root;
        }

        return null;
    }

    private static bool Contains(NavigationItem node, NavigationItem target)
    {
        foreach (var child in node.Children)
        {
            if (ReferenceEquals(child, target)) return true;
            if (Contains(child, target)) return true;
        }

        return false;
    }

    /// <summary>
    /// 活动页 → 侧栏高亮的反向同步。
    /// <para>
    /// 点标签页切换、或关掉标签后 AvalonDock 自动把相邻页切成活动页时，只有工作区换了页，
    /// 侧栏仍停在原菜单项上 —— 用户看到「内容已经换了，左边还亮着上一个页面」。
    /// 这里按 <see cref="PaneViewModel.ContentId"/> 反查菜单项（菜单页的 WpfTypeName 就是面板 ContentId，
    /// 面板型菜单带 <c>pane:</c> 前缀需要剥掉再比），命中就同步顶栏模块与侧栏高亮。
    /// </para>
    /// <para>
    /// 同步时不重复走 <see cref="OnSelectedMenuItemChanged"/> 的打开逻辑：能匹配上的页面
    /// 此刻已经是活动页，再 Open 一次只会白白 Activate 一轮（还会和 ActiveDocumentChanged 互踢）。
    /// </para>
    /// </summary>
    private void SyncMenuSelectionToActiveDocument()
    {
        var active = Workspace.ActiveDocument;
        if (active is null || string.IsNullOrWhiteSpace(active.ContentId)) return;

        var target = FindMenuItemByContentId(MenuItems, active.ContentId);
        if (target is null || ReferenceEquals(target, SelectedMenuItem)) return;
        if (target.IsGroup) return;

        // 先切模块：模块变了侧栏会重建，高亮要落在重建后的树上，
        // 所以 SetMenuSelection 必须在 SelectedModule 之后调用。
        var module = FindTopLevelAncestor(target);
        if (module is not null && !ReferenceEquals(module, SelectedModule))
            SelectedModule = module;

        SetMenuSelection(MenuItems, target);

        _syncingMenuFromDocument = true;
        try
        {
            SelectedMenuItem = target;
        }
        finally
        {
            _syncingMenuFromDocument = false;
        }
    }

    /// <summary>按面板 ContentId 在菜单树里找对应菜单项（面板型菜单剥掉 <c>pane:</c> 前缀再比）。</summary>
    private static NavigationItem? FindMenuItemByContentId(IEnumerable<NavigationItem> items, string contentId)
    {
        foreach (var item in items)
        {
            var typeName = item.WpfTypeName;
            if (!string.IsNullOrWhiteSpace(typeName) && !item.IsGroup)
            {
                if (string.Equals(typeName, contentId, StringComparison.OrdinalIgnoreCase))
                    return item;

                if (typeName.StartsWith(WorkspaceService.PaneKeyPrefix, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(typeName[WorkspaceService.PaneKeyPrefix.Length..], contentId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return item;
                }
            }

            var hit = FindMenuItemByContentId(item.Children, contentId);
            if (hit is not null) return hit;
        }

        return null;
    }

    /// <summary>
    /// 构建折叠态（图标条）用的扁平列表：按分组顺序把所有叶子页摊平，
    /// 分组之间插入一个不可点击的分隔标记（<see cref="NavigationItem.IsGroup"/> = true）。
    /// </summary>
    private void RebuildCollapsedMenuItems()
    {
        CollapsedMenuItems.Clear();

        // 只列当前大模块：折叠态与展开态侧栏同源同内容
        var module = SelectedModule;
        if (module is null) return;

        var first = true;
        foreach (var group in module.Children)
        {
            var leaves = new List<NavigationItem>();
            CollectLeaves(group, leaves);
            if (leaves.Count == 0) continue;

            // 分隔标记：沿用 NavigationItem，只用来画一条横线（IsGroup=true、无图标）。
            // 首组之前不加，否则侧栏顶部会凭空多出一条横线。
            if (!first)
            {
                CollapsedMenuItems.Add(new NavigationItem
                {
                    Name = group.Name,
                    NameEn = group.NameEn,
                    ResourceKey = group.ResourceKey,
                    DisplayName = group.DisplayName,
                    Icon = null,
                    WpfTypeName = null,   // ⊳ IsGroup = true，不可点击
                    Path = group.Path,
                });
            }

            first = false;

            foreach (var leaf in leaves)
                CollapsedMenuItems.Add(leaf);
        }
    }

    private static void CollectLeaves(NavigationItem item, List<NavigationItem> output)
    {
        if (item.Children.Count == 0)
        {
            if (!item.IsGroup) output.Add(item);
            return;
        }

        foreach (var child in item.Children)
            CollectLeaves(child, output);
    }

    // ---------------------------------------------------------------- 菜单搜索 / 命令面板

    partial void OnMenuSearchTextChanged(string value)
    {
        ApplyMenuFilter();
        EnsureModuleHasVisibleItem();
        RebuildCollapsedMenuItems();
    }

    /// <summary>
    /// 搜索命中的页面不在当前大模块时，自动切到命中的那个模块。
    /// <para>
    /// 顶栏只剩两个大模块后，侧栏一次只渲染一个模块的菜单；
    /// 若用户在「WCS系统」下搜「用户管理」，当前模块里一个都匹配不上，
    /// 侧栏会整片空掉——看起来像搜索坏了，其实是模块没跟着切。
    /// </para>
    /// </summary>
    private void EnsureModuleHasVisibleItem()
    {
        if (string.IsNullOrWhiteSpace(MenuSearchText)) return;
        if (SelectedModule is null) return;

        if (LeavesOf(SelectedModule).Any(i => i.IsVisible)) return;

        var hit = ModuleItems.FirstOrDefault(m => LeavesOf(m).Any(i => i.IsVisible));
        if (hit is not null && !ReferenceEquals(hit, SelectedModule))
            SelectedModule = hit;
    }

    /// <summary>某个大模块下的全部叶子页（不受可见性影响）。</summary>
    private static List<NavigationItem> LeavesOf(NavigationItem module)
    {
        var leaves = new List<NavigationItem>();
        foreach (var child in module.Children) CollectLeaves(child, leaves);
        return leaves;
    }

    /// <summary>
    /// 按关键字过滤菜单：自身命中或含命中后代的分组保留可见，
    /// 命中项所属的祖先链一并展开，让用户直接看到搜索结果。
    /// </summary>
    private void ApplyMenuFilter()
    {
        var keyword = MenuSearchText?.Trim();

        // 空关键字：恢复全部可见
        if (string.IsNullOrEmpty(keyword))
        {
            foreach (var item in _allMenuItems)
                item.IsVisible = true;

            return;
        }

        foreach (var item in _allMenuItems)
        {
            var selfMatch = item.DisplayName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                            || item.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                            || item.NameEn.Contains(keyword, StringComparison.OrdinalIgnoreCase);

            item.IsVisible = selfMatch;

            // 命中子项时父分组必须保留，否则用户看不到路径
            if (HasVisibleDescendant(item))
                item.IsVisible = true;
        }

        // 命中项所在的分组要展开，否则结果藏在收起的节点里
        foreach (var item in _allMenuItems.Where(i => i.Children.Count > 0 && i.IsVisible))
            item.IsExpanded = HasVisibleLeaf(item);
    }

    /// <summary>子树里是否存在可见的叶子页（可点击项）。</summary>
    private static bool HasVisibleLeaf(NavigationItem item)
    {
        foreach (var child in item.Children)
        {
            if (!child.IsVisible) continue;
            if (child.IsLeaf) return true;
            if (HasVisibleLeaf(child)) return true;
        }

        return false;
    }

    private static bool HasVisibleDescendant(NavigationItem item)
    {
        foreach (var child in item.Children)
        {
            if (child.IsVisible || HasVisibleDescendant(child)) return true;
        }

        return false;
    }

    private void RebuildCommandItems()
    {
        CommandItems.Clear();

        foreach (var item in _allMenuItems.Where(i => !i.IsGroup).OrderBy(i => i.Path).ThenBy(i => i.DisplayName))
            CommandItems.Add(item);
    }

    partial void OnIsCommandPaletteOpenChanged(bool value)
    {
        if (!value) return;

        // 从顶栏搜索框进来时把关键字带过去，用户不用重新敲一遍
        CommandSearchText = MenuSearchText?.Trim() ?? string.Empty;
        RefreshCommandItems();
    }

    partial void OnCommandSearchTextChanged(string value) => RefreshCommandItems();

    private void RefreshCommandItems()
    {
        // 命令面板直接复用 MenuItems 之外的一份全量副本做过滤显示：
        // 这里通过重建 CommandItems 实现（命令面板打开时才过滤，不影响左侧菜单树）
        CommandItems.Clear();

        var keyword = CommandSearchText?.Trim();

        var candidates = _allMenuItems
            .Where(i => !i.IsGroup)
            .Where(i => string.IsNullOrEmpty(keyword)
                        || i.DisplayName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                        || i.NameEn.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                        || (i.Path?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false))
            .OrderBy(i => i.Path)
            .ThenBy(i => i.DisplayName);

        foreach (var item in candidates) CommandItems.Add(item);

        CommandSelectedIndex = CommandItems.Count > 0 ? 0 : -1;
    }

    [RelayCommand]
    private void OpenCommandPalette()
    {
        IsCommandPaletteOpen = true;
    }

    [RelayCommand]
    private void CloseCommandPalette()
    {
        IsCommandPaletteOpen = false;
    }

    /// <summary>
    /// 切换全局仿真。开启后平台会阻止真实设备连接，并通知视觉域断开已连接的真实相机，
    /// 只允许虚拟相机/虚拟设备工作。
    /// </summary>
    [RelayCommand]
    private async Task ToggleSimulationAsync()
    {
        var target = !_simulation.IsEnabled;

        try
        {
            await _simulation.SetEnabledAsync(
                target,
                scenario: target ? "Manual" : null,
                reason: L("Main.SimulationReason"));

            StatusMessage = target ? L("Main.SimulationOn") : L("Main.SimulationOff");
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            _notificationService.Error(string.Format(L("Main.SimulationFailed"), ex.Message), "Simulation");
        }
    }

    [RelayCommand]
    private void MoveCommandSelection(string direction)
    {
        if (CommandItems.Count == 0) return;

        var delta = direction == "up" ? -1 : 1;
        var next = CommandSelectedIndex + delta;

        CommandSelectedIndex = next < 0
            ? CommandItems.Count - 1
            : next >= CommandItems.Count ? 0 : next;
    }

    [RelayCommand]
    private void ExecuteCommand()
    {
        if (CommandSelectedIndex < 0 || CommandSelectedIndex >= CommandItems.Count) return;

        var item = CommandItems[CommandSelectedIndex];

        IsCommandPaletteOpen = false;
        MenuSearchText = string.Empty;

        SelectMenuItem(item);
    }

    // ---------------------------------------------------------------- 外观

    partial void OnSelectedThemeChanged(ThemeDefinition? value)
    {
        if (value is null) return;

        // 由 SyncSelectedTheme 反向同步进来的，不再回头调 ApplyTheme，避免「设置→换肤→再设置」打转
        if (_syncingTheme) return;

        _themeService.ApplyTheme(value.Key);
        IsDarkMode = _themeService.CurrentTheme.IsDark;
        StatusMessage = string.Format(L("Main.ThemeSwitched"), value.Name);
    }

    /// <summary>
    /// 把「偏好设置」里的主题选中项对齐到真正生效的主题。
    /// <para>
    /// ApplyTheme 会写回偏好并广播 ThemeChanged，此时下拉框仍停在旧项上，
    /// 会出现「界面已经换了、下拉还标着上一套」的自相矛盾状态。
    /// </para>
    /// </summary>
    private void SyncSelectedTheme()
    {
        var current = _themeService.CurrentTheme;
        if (current is null || ReferenceEquals(_selectedTheme, current)) return;

        _syncingTheme = true;
        try
        {
            SelectedTheme = current;
            IsDarkMode = current.IsDark;
        }
        finally
        {
            _syncingTheme = false;
        }
    }

    private bool _syncingTheme;

    partial void OnSelectedLanguageChanged(LanguageDefinition? value)
    {
        if (value is null) return;

        _languageService.SetLanguage(value.Code);
        StatusMessage = string.Format(L("Main.LanguageSwitched"), value.DisplayName);
    }

    partial void OnFontScaleChanged(double value)
    {
        _themeService.SetFontScale(value);
        StatusMessage = string.Format(L("Main.FontScaleChanged"), value);
    }

    partial void OnIsDarkModeChanged(bool value)
    {
        _themeService.SetDarkMode(value);
        StatusMessage = value ? L("Main.DarkModeOn") : L("Main.DarkModeOff");
    }

    partial void OnIsSidebarCollapsedChanged(bool value)
    {
        _preferences.Set(PreferenceKeys.SidebarCollapsed, value);
        OnPropertyChanged(nameof(SidebarColumnWidth));
        OnPropertyChanged(nameof(SidebarToggleToolTip));
    }

    /// <summary>折叠按钮的提示文案随状态变化（折叠 / 展开）。</summary>
    public string SidebarToggleToolTip
        => IsSidebarCollapsed ? L("Main.ExpandSidebar") : L("Main.CollapseSidebar");

    partial void OnSidebarWidthChanged(double value)
    {
        // 拖到 MinSidebarWidth 以下不再落盘（列宽仍随拖动变化，只是不记住）。
        if (value < MinSidebarWidth) return;
        _preferences.Set(PreferenceKeys.SidebarWidth, value);
        OnPropertyChanged(nameof(SidebarColumnWidth));
    }

    [RelayCommand]
    private void ToggleSidebar()
    {
        var collapsed = !IsSidebarCollapsed;

        // 折叠成图标条时，把有子菜单的分组全部收起——
        // 再次展开时分组保持收起状态，由用户按需点开，避免一次性铺满整个侧栏。
        if (collapsed)
        {
            foreach (var item in _allMenuItems.Where(i => i.Children.Count > 0))
                item.IsExpanded = false;
        }

        IsSidebarCollapsed = collapsed;
    }

    [RelayCommand]
    private void IncreaseFont() => FontScale = Math.Min(1.6, Math.Round(FontScale + 0.1, 2));

    [RelayCommand]
    private void DecreaseFont() => FontScale = Math.Max(0.85, Math.Round(FontScale - 0.1, 2));

    [RelayCommand]
    private void ResetFont() => FontScale = 1.0;

    // ---------------------------------------------------------------- 导航 / 工作区

    partial void OnSelectedMenuItemChanged(NavigationItem? value)
    {
        if (value is null || value.IsGroup) return;

        // 由「活动页反向同步」写进来的选中项：目标页已经是活动页，不要再打开一遍。
        if (_syncingMenuFromDocument) return;

        // 动作型菜单（action: 前缀）：由插件登记的执行体处理，不进入页面导航。
        // 典型如视觉插件的「新建方案 / 运行一次 / 相机设置」——它们是命令与弹窗，没有可停靠页面。
        if (_menuActions.IsActionKey(value.WpfTypeName))
        {
            var executed = _menuActions.TryExecute(value.WpfTypeName!);
            StatusMessage = executed
                ? string.Format(L("Main.CurrentPage"), value.DisplayName)
                : string.Format(L("Main.CannotOpenPage"), value.WpfTypeName);
            Breadcrumb = string.IsNullOrEmpty(value.Path) ? value.DisplayName : $"{value.Path} / {value.DisplayName}";
            return;
        }

        var pane = _workspaceService.OpenMenuPage(value);

        StatusMessage = pane is null
            ? string.Format(L("Main.CannotOpenPage"), value.WpfTypeName)
            : string.Format(L("Main.CurrentPage"), pane.Title);
        Breadcrumb = string.IsNullOrEmpty(value.Path) ? value.DisplayName : $"{value.Path} / {value.DisplayName}";
    }

    [RelayCommand]
    private void SelectMenuItem(NavigationItem? item)
    {
        if (item is null) return;

        // 从命令面板 / 折叠图标条跳转过来的页面可能不在当前模块下，
        // 此时同步切换顶栏模块，否则侧栏会停在与当前页无关的模块上。
        var module = FindTopLevelAncestor(item);
        if (module is not null && !ReferenceEquals(module, SelectedModule))
            SelectedModule = module;

        SetMenuSelection(MenuItems, item);

        // 重复点击同一个左侧菜单项：SelectedMenuItem 已经是它，属性变更回调不会再触发，
        // 于是「关掉标签后再点这一页」会毫无反应。这里补一次兜底：选中项没变但页面上
        // 已经不在工作区时，主动重新打开；动作型菜单（action:）本来就不产出页面，跳过。
        if (ReferenceEquals(SelectedMenuItem, item)
            && !_menuActions.IsActionKey(item.WpfTypeName)
            && !_workspaceService.IsMenuPageOpen(item))
        {
            _workspaceService.OpenMenuPage(item);
        }

        SelectedMenuItem = item;
    }

    /// <summary>
    /// TagsView 上关闭单个标签：关闭后若关掉的是当前页，AvalonDock 会自动把相邻页切为活动页。
    /// </summary>
    [RelayCommand]
    private void CloseDocument(PaneViewModel? pane)
    {
        if (pane is null) return;

        var title = pane.Title;
        pane.Close();
        StatusMessage = string.Format(L("Main.ClosedOne"), title);
    }

    /// <summary>关闭除当前页之外的全部标签。</summary>
    [RelayCommand]
    private void CloseOtherDocuments()
    {
        var active = Workspace.ActiveDocument;

        foreach (var doc in Workspace.Documents.ToList())
        {
            if (ReferenceEquals(doc, active)) continue;
            doc.Close();
        }

        StatusMessage = L("Main.ClosedOthers");
    }

    /// <summary>
    /// 刷新当前页：向页面 ViewModel 上的 <c>RefreshCommand</c>（无则 <c>InitializeCommand</c>）转发。
    /// 用反射而不是强类型调用，是因为分页/看板等页面类型全部来自插件，
    /// 宿主不可能引用它们的具体类型。
    /// </summary>
    [RelayCommand]
    private void RefreshActiveTab()
    {
        var document = Workspace.ActiveDocument;
        var viewModel = (document?.Content as System.Windows.FrameworkElement)?.DataContext;

        if (viewModel is null)
        {
            StatusMessage = L("Main.RefreshTabNoTarget");
            return;
        }

        var command = viewModel.GetType().GetProperty("RefreshCommand")?.GetValue(viewModel) as System.Windows.Input.ICommand
                      ?? viewModel.GetType().GetProperty("InitializeCommand")?.GetValue(viewModel) as System.Windows.Input.ICommand;

        if (command is null || !command.CanExecute(null))
        {
            StatusMessage = L("Main.RefreshTabNoTarget");
            return;
        }

        command.Execute(null);
        StatusMessage = string.Format(L("Main.TabRefreshed"), document?.Title ?? string.Empty);
    }

    [RelayCommand]
    private void TogglePane(PaneViewModel? pane)
    {
        if (pane is null) return;
        Workspace.Toggle(pane);
    }

    [RelayCommand]
    private void SaveLayout()
        => StatusMessage = _workspaceService.SaveLayout() ? L("Main.LayoutSaved") : L("Main.LayoutSaveFailed");

    [RelayCommand]
    private void ResetLayout()
    {
        _workspaceService.ResetLayout();
        StatusMessage = L("Main.LayoutReset");
    }

    [RelayCommand]
    private void CloseActiveDocument()
    {
        var active = Workspace.ActiveDocument;
        if (active is null) return;

        active.Close();
        StatusMessage = string.Format(L("Main.ClosedOne"), active.Title);
    }

    [RelayCommand]
    private void CloseAllDocuments()
    {
        _workspaceService.CloseAllDocuments();
        StatusMessage = L("Main.ClosedAll");
    }

    [RelayCommand]
    private void OpenPluginManager()
    {
        var pane = _workspaceService.OpenPane(new DockPaneDefinition
        {
            Key = "host.pluginmanager",
            Title = L("Plugin.Title"),
            TitleEn = "Plugin Manager",
            TitleKey = "Plugin.Title",
            WpfTypeName = "WhTechGP.Presentation.Views.PluginManagerView",
            Icon = "Puzzle",
            Kind = DockPaneKind.Document,
            AllowMultiple = false,
        });

        StatusMessage = pane is null
            ? string.Format(L("Main.CannotOpenPage"), "WhTechGP.Presentation.Views.PluginManagerView")
            : string.Format(L("Main.CurrentPage"), L("Plugin.Title"));
    }

    [RelayCommand]
    private void OpenSystemMonitor()
    {
        var pane = _workspaceService.OpenPane(new DockPaneDefinition
        {
            Key = "host.systemmonitor",
            Title = L("Monitor.TitleShort"),
            TitleEn = "System Monitor",
            TitleKey = "Monitor.TitleShort",
            WpfTypeName = "WhTechGP.Presentation.Views.SystemMonitorView",
            Icon = "MonitorDashboard",
            Kind = DockPaneKind.Document,
            AllowMultiple = false,
        });

        StatusMessage = pane is null
            ? string.Format(L("Main.CannotOpenPage"), "WhTechGP.Presentation.Views.SystemMonitorView")
            : string.Format(L("Main.CurrentPage"), L("Monitor.TitleShort"));
    }

    [RelayCommand]
    private void Logout()
    {
        Dispose();
        _authService.Logout();
        LogoutRequested?.Invoke();
    }

    /// <summary>登出后由 App 订阅以切回登录窗口。</summary>
    public event Action? LogoutRequested;

    // ---------------------------------------------------------------- 状态栏

    public async Task RefreshSystemStatusAsync()
    {
        try
        {
            var results = await _healthCheckService.CheckAllAsync();
            var database = results.FirstOrDefault(r => string.Equals(r.Name, "Database", StringComparison.OrdinalIgnoreCase));

            IsDatabaseHealthy = database?.Healthy ?? false;
            HealthText = results.All(r => r.Healthy)
                ? L("Main.HealthOk")
                : L("Main.HealthError") + string.Join("；", results.Where(r => !r.Healthy).Select(r => r.Name));

            ActiveAlarmCount = await _alarmService.CountActiveAsync();
            RunningJobCount = _jobScheduler.Jobs.Count(j => j.IsRunning && j.Enabled);
        }
        catch
        {
            HealthText = L("Main.HealthUnavailable");
        }
    }

    // ---------------------------------------------------------------- 事件 / 释放

    private void OnNotificationPublished(object? sender, NotificationItem item)
        => StatusMessage = item.Level == NotificationLevel.Error
            ? string.Format(L("Main.NotificationError"), item.Message)
            : item.Message;

    private void OnActiveAlarmCountChanged(object? sender, long count) => ActiveAlarmCount = count;

    private void OnSimulationChanged(object? sender, SimulationChangedEventArgs e)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(new Action(() => ApplySimulationState(e)));
            return;
        }

        ApplySimulationState(e);
    }

    private void ApplySimulationState(SimulationChangedEventArgs e)
    {
        IsSimulationMode = e.IsEnabled;
        StatusMessage = e.IsEnabled ? L("Main.SimulationOn") : L("Main.SimulationOff");
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        // 品牌名留空时走 AppTitle 资源，切语言后需刷新（配置覆盖为固定值时无副作用）
        OnPropertyChanged(nameof(BrandName));
        OnPropertyChanged(nameof(SimulationBadgeText));
        OnPropertyChanged(nameof(SimulationToggleText));
        OnPropertyChanged(nameof(SimulationHint));

        // 1）菜单树（名称可能来自资源键）
        _menuService.Localize(MenuItems);
        RebuildCommandItems();
        RebuildCollapsedMenuItems();
        OnPropertyChanged(nameof(SidebarToggleToolTip));

        // 2）已打开面板的标签页标题（打开时已固化，必须重新解析）
        _workspaceService.LocalizePanes();

        // 3）本 VM 自己产出的文案
        WindowTitle = string.IsNullOrEmpty(CurrentUserDisplay)
            ? L("AppTitle")
            : string.Format(L("Main.WindowTitle"), CurrentUserDisplay);

        var active = Workspace.ActiveDocument;
        StatusMessage = active is null || string.IsNullOrWhiteSpace(active.Title)
            ? L("StatusReady")
            : string.Format(L("Main.CurrentPage"), active.Title);

        if (SelectedMenuItem is { } selected)
            Breadcrumb = string.IsNullOrEmpty(selected.Path)
                ? selected.DisplayName
                : $"{selected.Path} / {selected.DisplayName}";

        PluginSummary = string.Format(L("Main.PluginSummary"),
            _pluginManager.Plugins.Count(p => p.State == PluginState.Loaded),
            _pluginManager.Plugins.Count);

        if (!IsDatabaseHealthy || HealthText == L("Main.HealthUnavailable"))
            HealthText = L("Main.HealthUnavailable");
    }

    /// <summary>内置角色名走资源键；自定义角色用数据库中的原名。</summary>
    private string LocalizeRoleName(string? roleCode, string fallback)
        => string.IsNullOrWhiteSpace(roleCode)
            ? fallback
            : _languageService.GetStringOrNull("Role.BuiltIn." + roleCode) ?? fallback;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _clockTimer.Stop();
        _statusTimer.Stop();

        _notificationService.Published -= OnNotificationPublished;
        _alarmService.ActiveCountChanged -= OnActiveAlarmCountChanged;
        _languageService.LanguageChanged -= OnLanguageChanged;
        _simulation.Changed -= OnSimulationChanged;
    }

    // ---------------------------------------------------------------- 工具

    private static void SetMenuSelection(IEnumerable<NavigationItem> items, NavigationItem target)
    {
        foreach (var item in items)
        {
            item.IsSelected = ReferenceEquals(item, target);
            if (item.Children.Count > 0) SetMenuSelection(item.Children, target);
        }
    }

    private static void Flatten(IEnumerable<NavigationItem> items, List<NavigationItem> output)
    {
        foreach (var item in items)
        {
            output.Add(item);
            if (item.Children.Count > 0) Flatten(item.Children, output);
        }
    }
}
