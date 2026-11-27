using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using AvalonDock.Controls;

namespace WhTechGP.Docking.Views;

/// <summary>
/// 停靠工作区视图：承载 AvalonDock 的 <c>DockingManager</c>，
/// DataContext 为 <see cref="DockWorkspaceViewModel"/>。
/// <para>
/// 为什么要在代码里刷背景色：AvalonDock 的 <c>GenericTheme</c> 自带一套「系统灰白」画刷，
/// 作用在 <c>LayoutPanelControl</c> / <c>LayoutDocumentPaneControl</c> / <c>LayoutDocumentControl</c>
/// 这些**模板内部**控件上，不跟宿主的 <c>Gp.Brush.*</c> 走。结果是深色主题下顶栏侧栏都黑了、
/// 中间内容区还是白的，页面标题（浅色文字）压在白底上等于隐形。这些控件由 AvalonDock 运行时
/// 生成，XAML 里拿不到，只能赋本地值覆盖（本地值优先级高于主题 Style 的 Setter）。
/// </para>
/// <para>
/// 三个触发点缺一不可：
/// ① <c>Loaded</c> —— 正常启动首次上色；
/// ② <c>LayoutUpdated</c> —— 新开标签/拖动停靠会生成新的面板容器，离屏快照（--shot-shell）
///    也不会触发 Loaded，只能靠布局事件兜住；
/// ③ 400ms 定时器 —— 换肤时 ThemeService 直接替换 <c>Application.Resources</c> 里的画刷对象，
///    ResourceDictionary 不抛变更事件，切主题不一定引发重新布局，只能轮询比对画刷引用。
/// </para>
/// <para>
/// 重复赋同一个画刷实例是幂等的（DP 值相等不触发失效），所以这里不做去重缓存——
/// 缓存会让「后来才生成的面板」永远拿不到颜色，那正是本轮修掉的那个 bug。
/// </para>
/// </summary>
public partial class DockWorkspaceView : UserControl
{
    private readonly DispatcherTimer _brushWatch;

    public DockWorkspaceView()
    {
        InitializeComponent();

        Loaded += (_, _) => ApplyDockBrushes();
        Unloaded += (_, _) => _brushWatch.Stop();

        DockManager.LayoutUpdated += (_, _) => ApplyDockBrushes();

        _brushWatch = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(400),
        };
        _brushWatch.Tick += (_, _) => ApplyDockBrushes();
        _brushWatch.Start();
    }

    /// <summary>内部的 DockingManager 实例（供宿主做布局操作）。</summary>
    public AvalonDock.DockingManager Manager => DockManager;

    private void ApplyDockBrushes()
    {
        if (TryFindResource("Gp.Brush.Page") is not Brush page) return;

        var text = TryFindResource("Gp.Brush.TextRegular") as Brush ?? page;

        // 只刷 AvalonDock 生成的容器控件；页面内容（业务视图）一格都不碰，
        // 它们各自用 Gp.Brush.* / CardStyle 定义外观。
        foreach (var child in EnumerateVisuals(this))
        {
            switch (child)
            {
                case LayoutPanelControl panel:
                    panel.Background = page;
                    break;
                case LayoutDocumentPaneControl documentPane:
                    documentPane.Background = page;
                    documentPane.Foreground = text;
                    break;
                case LayoutAnchorablePaneControl anchorablePane:
                    anchorablePane.Background = page;
                    anchorablePane.Foreground = text;
                    break;
                case LayoutDocumentControl document:
                    document.Background = page;
                    document.Foreground = text;
                    break;
                case LayoutAnchorableControl anchorable:
                    anchorable.Background = page;
                    anchorable.Foreground = text;
                    break;
            }
        }
    }

    private static IEnumerable<DependencyObject> EnumerateVisuals(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;

            foreach (var grandChild in EnumerateVisuals(child))
                yield return grandChild;
        }
    }
}
