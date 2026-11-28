using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Models;
using WhTechGP.Application.ViewModels;

namespace WhTechGP.Presentation.Views;

/// <summary>
/// 主窗口：顶部栏（一级模块菜单）+ 左侧多级侧边栏 + 顶部标签页 TagsView
/// + AvalonDock 停靠工作区 + 状态栏 + 命令面板。
/// 窗口级快捷键集中在此注册，避免散落在各页面中重复实现。
/// </summary>
public partial class MainWindow : Window
{
    private WindowState _lastWindowState = WindowState.Normal;
    private WindowStyle _lastWindowStyle = WindowStyle.SingleBorderWindow;

    /// <summary>模块溢出浮层首次打开时会同步一次选中项，此处用于屏蔽那一次误判的「关闭」。</summary>
    private bool _moduleOverflowSyncing;

    /// <summary>模块项实测宽度缓存：key 见 <see cref="ModuleWidthKey"/>。</summary>
    private readonly Dictionary<string, double> _moduleItemWidths = new(StringComparer.Ordinal);

    /// <summary>上次参与计算的模块区宽度（拖拽窗口时避免每像素都重排一次）。</summary>
    private double _lastModuleAreaWidth = -1;

    /// <summary>重排重入保护：量宽度时会临时把所有模块都摆上顶栏，期间不许再进来。</summary>
    private bool _moduleReflowBusy;

    /// <summary>
    /// 侧栏是否由「窗口变窄」自动折叠。用于窗口变宽时只还原自动折叠的那一次，
    /// 不覆盖用户手动折叠的意图（手动 Ctrl+B / 点折叠按钮会清除此标记）。
    /// </summary>
    private bool _autoCollapsedByWidth;

    /// <summary>已经挂过事件的 ViewModel，DataContext 换人时用来退订。</summary>
    private MainViewModel? _hookedModulesVm;

    public MainWindow()
    {
        InitializeComponent();
        RegisterShortcuts();

        // 顶栏模块排布：首次布局与宽度变化都要重算（窗口可缩放、模块名随语言变长变短）
        ModuleArea.SizeChanged += (_, _) => ReflowTopModules();
        DataContextChanged += OnWindowDataContextChanged;
        Loaded += (_, _) => ReflowTopModules(force: true);

        // 响应式侧栏：窄窗口自动折叠成图标条，给内容区让出空间；
        // 宽回来只还原「自动折叠」的那次，不动用户手动折叠的选择。
        SizeChanged += OnWindowSizeChangedForSidebar;
    }

    private void RegisterShortcuts()
    {
        // Ctrl+S：保存当前停靠布局
        InputBindings.Add(new KeyBinding(
            new RelayCommand(SaveLayout), Key.S, ModifierKeys.Control));

        // Ctrl+W：关闭当前文档
        InputBindings.Add(new KeyBinding(
            new RelayCommand(CloseActiveDocument), Key.W, ModifierKeys.Control));

        // Ctrl+Shift+W：关闭全部文档
        InputBindings.Add(new KeyBinding(
            new RelayCommand(CloseAllDocuments), Key.W, ModifierKeys.Control | ModifierKeys.Shift));

        // Ctrl+K：打开命令面板（快速跳转到任意页面）
        InputBindings.Add(new KeyBinding(
            new RelayCommand(OpenCommandPalette), Key.K, ModifierKeys.Control));

        // Ctrl+B：折叠 / 展开侧边栏
        InputBindings.Add(new KeyBinding(
            new RelayCommand(ToggleSidebar), Key.B, ModifierKeys.Control));

        // Ctrl+= / Ctrl+-：字号
        InputBindings.Add(new KeyBinding(
            new RelayCommand(IncreaseFont), Key.OemPlus, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(
            new RelayCommand(DecreaseFont), Key.OemMinus, ModifierKeys.Control));

        // Esc：关闭命令面板
        InputBindings.Add(new KeyBinding(
            new RelayCommand(CloseCommandPalette), new KeyGesture(Key.Escape)));

        // F11：全屏
        InputBindings.Add(new KeyBinding(
            new RelayCommand(ToggleFullScreen), Key.F11, ModifierKeys.None));
    }

    private MainViewModel? ViewModel => DataContext as MainViewModel;

    // ---------------------------------------------------------------- 侧栏菜单

    private void OnMenuSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is WhTechGP.Application.Models.NavigationItem item && ViewModel is { } vm)
            vm.SelectMenuItemCommand.Execute(item);
    }

    /// <summary>
    /// 侧栏里「有子菜单的主菜单项」点击即收缩 / 展开。
    /// <para>
    /// 有两处坑必须处理，否则表现为「点了没反应」或「一次点两层」：
    /// ① 这是<b>隧道</b>事件，会从外层分组一路打到内层。只有真正被点中的那一层才该响应，
    ///    否则点二级分组会连带把一级分组一起收起来。
    /// ② 点在上面的展开箭头上时要让开 —— 模板里的 <c>Expander</c>（ToggleButton）自己会切换，
    ///    这里再切一次等于切了两下，效果就是「还是没展开 / 没收起」。
    /// </para>
    /// <para>
    /// 分组行不承载页面，因此顺带把事件标记为已处理，
    /// 避免「点开了分组，同时侧栏高亮跳到一个没有内容的容器节点上」。
    /// </para>
    /// </summary>
    private void OnMenuItemPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TreeViewItem item || !item.HasItems) return;
        if (e.OriginalSource is not DependencyObject source) return;
        if (!ReferenceEquals(FindAncestor<TreeViewItem>(source), item)) return;
        if (FindAncestor<ToggleButton>(source) is not null) return;

        item.IsExpanded = !item.IsExpanded;
        e.Handled = true;
    }

    /// <summary>从可视树 / 逻辑树向上找最近的指定类型祖先（含自身）。</summary>
    private static T? FindAncestor<T>(DependencyObject? node) where T : DependencyObject
    {
        while (node is not null)
        {
            if (node is T hit) return hit;

            node = node is Visual
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }

        return null;
    }

    /// <summary>
    /// 折叠态（图标条）里点击图标：打开对应页面。
    /// 选择项随后被清空——图标条不进「选中」状态，避免和展开态的树选中态互相干扰。
    /// </summary>
    private void OnCollapsedMenuSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not ListBox list) return;
        if (list.SelectedItem is not WhTechGP.Application.Models.NavigationItem item) return;
        if (item.IsGroup) return;

        ViewModel?.SelectMenuItemCommand.Execute(item);

        // 清空选中：既让图标条不残留高亮，也保证再次点同一项仍能触发
        list.SelectedItem = null;
    }

    private void OnSidebarResize(object sender, DragCompletedEventArgs e)
    {
        if (ViewModel is not { } vm) return;

        var width = WorkspaceGrid.ColumnDefinitions[0].ActualWidth;
        // 低于 MinSidebarWidth 时不落盘：6 字菜单项在那里放不下。
        if (width >= MainViewModel.MinSidebarWidth) vm.SidebarWidth = width;
    }

    /// <summary>
    /// 响应式侧栏折叠阈值：小于 1100 折叠、大于等于 1280 还原。
    /// 中间地带留滞回区间，避免窗口在阈值附近轻微拖动时反复折叠/展开抖动。
    /// </summary>
    private const double SidebarAutoCollapseWidth = 1100;
    private const double SidebarAutoExpandWidth = 1280;

    private void OnWindowSizeChangedForSidebar(object sender, SizeChangedEventArgs e)
    {
        if (ViewModel is not { } vm) return;
        // 窗口最小化 / 还没完成布局时不参与判断
        if (e.NewSize.Width <= 0) return;

        if (e.NewSize.Width < SidebarAutoCollapseWidth && !vm.IsSidebarCollapsed)
        {
            vm.IsSidebarCollapsed = true;
            _autoCollapsedByWidth = true;
        }
        else if (e.NewSize.Width >= SidebarAutoExpandWidth && vm.IsSidebarCollapsed && _autoCollapsedByWidth)
        {
            vm.IsSidebarCollapsed = false;
            _autoCollapsedByWidth = false;
        }
    }

    // ---------------------------------------------------------------- TagsView 标签条滚动

    /// <summary>每次点击左右按钮滚动的距离（约等于两个标签的宽度）。</summary>
    private const double TagScrollStep = 180;

    /// <summary>
    /// 标签条用「隐藏横向滚动条 + 左右按钮」而不是 Auto 滚动条：
    /// Auto 时那条横条会占掉标签行的高度（本机 150% 缩放下约 16 DIP），
    /// 40px 的行里标签只能露出一半，看起来像界面被压坏了。
    /// </summary>
    private void OnTagScrollLeft(object sender, RoutedEventArgs e) => ScrollTags(-TagScrollStep);

    private void OnTagScrollRight(object sender, RoutedEventArgs e) => ScrollTags(TagScrollStep);

    private void ScrollTags(double delta)
    {
        var target = Math.Clamp(TagScroll.HorizontalOffset + delta, 0, TagScroll.ScrollableWidth);
        TagScroll.ScrollToHorizontalOffset(target);
        UpdateTagScrollButtons();
    }

    private void OnTagScrollChanged(object sender, ScrollChangedEventArgs e) => UpdateTagScrollButtons();

    /// <summary>
    /// 鼠标滚轮在标签条上横滚（标签溢出时最自然的手势）。
    /// 没有可滚内容时不处理，把事件放回上层，避免「滚轮在标签条上失效」。
    /// </summary>
    private void OnTagStripMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (TagScroll.ScrollableWidth <= 0.5) return;

        ScrollTags(e.Delta > 0 ? -TagScrollStep : TagScrollStep);
        e.Handled = true;
    }

    /// <summary>按钮在两端置灰，让「已经到头了」这件事可见。</summary>
    private void UpdateTagScrollButtons()
    {
        TagScrollLeftButton.IsEnabled = TagScroll.HorizontalOffset > 0.5;
        TagScrollRightButton.IsEnabled = TagScroll.HorizontalOffset < TagScroll.ScrollableWidth - 0.5;
    }

    // ---------------------------------------------------------------- 顶栏

    /// <summary>
    /// 顶栏搜索框回车：直接打开命令面板并按当前关键字过滤。
    /// 顶栏只有一个输入框，用户期望「输入即找页面」，不必先记 Ctrl+K。
    /// </summary>
    private void OnTopSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Down)) return;

        OpenCommandPalette();
        e.Handled = true;
    }

    private void OnSettingsToggle(object sender, RoutedEventArgs e)
        => SettingsPopup.IsOpen = !SettingsPopup.IsOpen;

    // 用户浮层已按需求整体注释（见 MainWindow.xaml 末尾的「用户菜单浮层（已注释）」），
    // 顶栏「退出」按钮改为直接绑定 LogoutCommand，浮层开关随之撤下。
    // 恢复浮层时取消注释即可：
    // private void OnUserMenuToggle(object sender, RoutedEventArgs e)
    //     => UserPopup.IsOpen = !UserPopup.IsOpen;

    private void OnNotificationClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } vm) return;

        // 消息入口直接打开系统监控——告警明细就在那边，比再做一个空的通知中心更实在
        vm.OpenSystemMonitorCommand.Execute(null);
    }

    private void OnFullScreenClick(object sender, RoutedEventArgs e) => ToggleFullScreen();

    /// <summary>
    /// 「⋯」模块溢出：顶栏放不下的一级模块在这里兜住（模块数量由插件决定，不能静默挤没）。
    /// </summary>
    private void OnModuleOverflowToggle(object sender, RoutedEventArgs e)
    {
        if (ModuleOverflowPopup.IsOpen)
        {
            ModuleOverflowPopup.IsOpen = false;
            return;
        }

        _moduleOverflowSyncing = true;
        ModuleOverflowPopup.IsOpen = true;

        // 浮层首次打开时，ListBox 会把 SelectedItem 同步成当前模块并触发一次
        // SelectionChanged —— 那不是「用户点了模块」。把标志位的复位排到 Loaded 优先级，
        // 保证同步已经发生完毕（含第二次打开、不触发同步的情况）之后再允许关闭。
        Dispatcher.BeginInvoke(
            new Action(() => _moduleOverflowSyncing = false),
            System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void OnModuleOverflowSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_moduleOverflowSyncing) return;

        // 下拉里的 SelectedItem 绑成 OneWay：当前模块一定被钉在顶栏上，不在这个下拉的
        // Items 里，若用 TwoWay，ListBox 会因「找不到该项」把自己的选中项置空，
        // 再把 null 写回 SelectedModule——左侧菜单整片就空了。所以显式回写用户点的那一项。
        if (e.AddedItems.Count > 0 && e.AddedItems[0] is NavigationItem picked
            && ViewModel is { } vm
            && !ReferenceEquals(vm.SelectedModule, picked))
        {
            vm.SelectedModule = picked;
        }

        ModuleOverflowPopup.IsOpen = false;
    }

    // ---------------------------------------------------------------- 顶栏模块排布

    /// <summary>
    /// DataContext 到位后订阅模块集合同步与选中模块变化。
    /// 用事件而不是重写 <c>OnDataContextChanged</c>：FrameworkElement 上那个不是 virtual。
    /// </summary>
    private void OnWindowDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_hookedModulesVm is not null)
        {
            _hookedModulesVm.ModuleItems.CollectionChanged -= OnModuleItemsChanged;
            _hookedModulesVm.PropertyChanged -= OnModulesViewModelPropertyChanged;
            _hookedModulesVm = null;
        }

        if (e.NewValue is MainViewModel vm)
        {
            vm.ModuleItems.CollectionChanged += OnModuleItemsChanged;
            vm.PropertyChanged += OnModulesViewModelPropertyChanged;
            _hookedModulesVm = vm;

            ReflowTopModulesSoon(force: true);
        }
    }

    /// <summary>
    /// 模块集合被整批重建（换语言、插件热重载）——模块名变了，缓存的宽度全部作废，必须重排。
    /// </summary>
    private void OnModuleItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => ReflowTopModulesSoon(force: true);

    /// <summary>
    /// 换了大模块：新选中的模块要钉到顶栏上（必要时顶掉顶栏最后一格），所以要重排。
    /// </summary>
    private void OnModulesViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.SelectedModule))
            ReflowTopModulesSoon(force: true);
    }

    /// <summary>
    /// 把重排排到 Loaded 优先级：此时布局已经稳定，顶栏用得上真实宽度。
    /// 直接同步调用会读到尚未排布的 0 宽度。
    /// </summary>
    private void ReflowTopModulesSoon(bool force)
        => Dispatcher.BeginInvoke(
            new Action(() => ReflowTopModules(force)),
            System.Windows.Threading.DispatcherPriority.Loaded);

    /// <summary>
    /// 按顶栏模块区的实测宽度，决定「哪几个模块留在顶栏、哪几个收进『⋯』下拉」。
    /// <para>
    /// 为什么不写死个数：模块名长度随语言变（「系统管理」↔「Administration」）、
    /// 字号可调、窗口可缩放，任何固定阈值都会在某个组合下露馅。早先那句
    /// <c>ModuleItems.Count &gt; 5</c> 就是这样——模块涨到 14 个后判定虽然为真，
    /// 但「⋯」按钮排在横向 <c>StackPanel</c> 末尾、早被顶出可视区，等于没有溢出入口，
    /// 排在后面的模块也就无从点起。
    /// </para>
    /// </summary>
    private void ReflowTopModules(bool force = false)
    {
        if (_moduleReflowBusy || ViewModel is not { } vm) return;

        var items = vm.ModuleItems;
        if (items.Count == 0) return;

        var area = ModuleArea.ActualWidth;
        if (area <= 1) return;
        if (!force && Math.Abs(area - _lastModuleAreaWidth) < 0.5) return;

        // 「⋯」按钮的宽度按**始终出现**预留：这样「排得下几个」与按钮当前可不可见无关，
        // 不会出现「按钮出现 → 列表变窄 → 又得多收一个 → 按钮消失」的来回抖动。
        var reserved = ModuleOverflowButton.Width
                       + ModuleOverflowButton.Margin.Left
                       + ModuleOverflowButton.Margin.Right;
        var available = Math.Max(60, area - reserved);

        _moduleReflowBusy = true;
        try
        {
            var widths = MeasureModuleItemWidths(vm, items);

            var used = 0d;
            var fit = 0;
            foreach (var width in widths)
            {
                if (used + width > available) break;
                used += width;
                fit++;
            }

            _lastModuleAreaWidth = area;
            vm.ApplyModuleOverflowSplit(fit);
        }
        finally
        {
            _moduleReflowBusy = false;
        }
    }

    /// <summary>
    /// 量出每个模块项在顶栏上的实际占宽（含项容器内边距；项的外边距由模板设为 0）。
    /// 结果按「字体｜字号｜显示名」缓存——窗口缩放不会改名，只有换语言或改字号才会失效。
    /// </summary>
    private double[] MeasureModuleItemWidths(MainViewModel vm, IReadOnlyList<NavigationItem> items)
    {
        var widths = new double[items.Count];
        var missing = false;

        for (var i = 0; i < items.Count; i++)
        {
            if (_moduleItemWidths.TryGetValue(ModuleWidthKey(items[i]), out var cached))
                widths[i] = cached;
            else
                missing = true;
        }

        if (!missing) return widths;

        // 有没量过的项（首帧 / 换语言 / 改字号）：临时把全部模块都摆上顶栏量一次。
        // 列表的 ItemsPanel 是普通 StackPanel（非虚拟化），所以 14 个项容器都会真实排出来，
        // 即便落在可视区外也有确定的 ActualWidth。量完由外层重新分配谁上顶栏谁进下拉。
        vm.ApplyModuleOverflowSplit(items.Count);
        ModuleList.UpdateLayout();

        var generator = ModuleList.ItemContainerGenerator;
        for (var i = 0; i < items.Count; i++)
        {
            if (generator.ContainerFromIndex(i) is not FrameworkElement container) continue;

            var width = container.ActualWidth + container.Margin.Left + container.Margin.Right;
            if (width <= 0) continue;

            widths[i] = width;
            _moduleItemWidths[ModuleWidthKey(items[i])] = width;
        }

        return widths;
    }

    /// <summary>
    /// 宽度缓存的键。除了模块名，还要带上字体与字号这两个会影响文本宽度的因素，
    /// 否则用户改了字号后会继续沿用旧宽度、把最后一格算多或算少。
    /// </summary>
    private string ModuleWidthKey(NavigationItem item)
    {
        var family = TryFindResource("GpFontFamily")?.ToString() ?? string.Empty;
        var scale = TryFindResource("AppBaseFontSize")?.ToString() ?? string.Empty;
        return $"{family}|{scale}|{item.DisplayName}";
    }

    // ---------------------------------------------------------------- 命令面板

    private void OpenCommandPalette()
    {
        if (ViewModel is not { } vm) return;

        vm.OpenCommandPaletteCommand.Execute(null);

        // 打开后把键盘焦点交给搜索框，用户可直接输入
        Dispatcher.BeginInvoke(() =>
        {
            if (FindName("CommandSearchBox") is TextBox box)
            {
                box.Focus();
                Keyboard.Focus(box);
            }
        });
    }

    private void CloseCommandPalette()
        => ViewModel?.CloseCommandPaletteCommand.Execute(null);

    private void OnPaletteBackgroundClick(object sender, MouseButtonEventArgs e)
        => CloseCommandPalette();

    private void OnCommandItemDoubleClick(object sender, MouseButtonEventArgs e)
        => ViewModel?.ExecuteCommandCommand.Execute(null);

    /// <summary>
    /// 命令面板内上下键移动选中项、回车执行，不跳出搜索框——
    /// 这是命令面板该有的手感，否则用户还得伸手去拿鼠标。
    /// </summary>
    private void OnCommandSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (ViewModel is not { } vm) return;

        switch (e.Key)
        {
            case Key.Down:
                vm.MoveCommandSelectionCommand.Execute("down");
                e.Handled = true;
                break;

            case Key.Up:
                vm.MoveCommandSelectionCommand.Execute("up");
                e.Handled = true;
                break;

            case Key.Enter:
                vm.ExecuteCommandCommand.Execute(null);
                e.Handled = true;
                break;

            case Key.Escape:
                CloseCommandPalette();
                e.Handled = true;
                break;
        }
    }

    // ---------------------------------------------------------------- 快捷操作

    private void SaveLayout() => ViewModel?.SaveLayoutCommand.Execute(null);

    private void CloseActiveDocument() => ViewModel?.CloseActiveDocumentCommand.Execute(null);

    private void CloseAllDocuments() => ViewModel?.CloseAllDocumentsCommand.Execute(null);

    private void ToggleSidebar()
    {
        // 用户手动切换后，侧栏状态归用户所有：清除「窗口宽度自动折叠」标记，
        // 之后窗口变宽也不会再自动展开覆盖用户的选择。
        _autoCollapsedByWidth = false;
        ViewModel?.ToggleSidebarCommand.Execute(null);
    }

    private void OnSidebarToggleClick(object sender, RoutedEventArgs e) => ToggleSidebar();

    private void IncreaseFont() => ViewModel?.IncreaseFontCommand.Execute(null);

    private void DecreaseFont() => ViewModel?.DecreaseFontCommand.Execute(null);

    private void ToggleFullScreen()
    {
        if (WindowState == WindowState.Maximized && WindowStyle == WindowStyle.None)
        {
            WindowStyle = _lastWindowStyle;
            WindowState = _lastWindowState;
            return;
        }

        _lastWindowState = WindowState;
        _lastWindowStyle = WindowStyle;

        WindowStyle = WindowStyle.None;
        WindowState = WindowState.Maximized;
    }
}
