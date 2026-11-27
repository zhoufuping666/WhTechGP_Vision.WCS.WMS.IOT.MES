using System.Windows.Media;

namespace WhTechGP.Docking;

/// <summary>
/// 停靠面板类型。
/// </summary>
public enum DockPaneKind
{
    /// <summary>文档类型：以标签页形式停靠在中央文档区。</summary>
    Document = 0,

    /// <summary>可停靠工具类面板：可停靠在左/右/下侧，也可浮动或自动隐藏。</summary>
    Anchorable = 1,
}

/// <summary>
/// 可停靠面板（<see cref="DockPaneKind.Anchorable"/>）的默认停靠方位。
/// </summary>
public enum DockSide
{
    Left = 0,
    Right = 1,
    Bottom = 2,
    Top = 3,
    /// <summary>第二左侧栏（与 Left 并排），用于「工具箱 + 流程树」同屏。</summary>
    Left2 = 4,
}

/// <summary>
/// 停靠面板定义：由插件或宿主声明一个可在工作区中显示的面板/文档。
/// </summary>
public class DockPaneDefinition
{
    /// <summary>面板唯一标识（同时作为 AvalonDock 布局序列化的 ContentId）。</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>标题（中文）。</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>标题（英文）。</summary>
    public string? TitleEn { get; set; }

    /// <summary>
    /// 标题的本地化资源键。设置后由工作区在语言切换时重新解析标题，
    /// 实现「标签页标题跟着语言变」；未设置则用 <see cref="Title"/> / <see cref="TitleEn"/>。
    /// </summary>
    public string? TitleKey { get; set; }

    /// <summary>面板内容视图类型全名；为空表示由宿主通过工厂提供内容。</summary>
    public string? WpfTypeName { get; set; }

    /// <summary>面板类型。</summary>
    public DockPaneKind Kind { get; set; } = DockPaneKind.Document;

    /// <summary>MaterialDesign 图标 Kind 名称。</summary>
    public string? Icon { get; set; }

    /// <summary>可停靠面板的默认方位。</summary>
    public DockSide Side { get; set; } = DockSide.Left;

    /// <summary>是否允许关闭。</summary>
    public bool CanClose { get; set; } = true;

    /// <summary>启动时是否显示（仅对可停靠面板有意义）。</summary>
    public bool AutoShow { get; set; } = true;

    /// <summary>是否允许重复打开多个实例（仅对文档有意义）。</summary>
    public bool AllowMultiple { get; set; }

    /// <summary>首选宽度（可停靠面板）。</summary>
    public double? PreferredWidth { get; set; }

    /// <summary>首选高度（可停靠面板）。</summary>
    public double? PreferredHeight { get; set; }

    /// <summary>排序序号。</summary>
    public int Sort { get; set; }

    /// <summary>内容工厂：优先于 <see cref="WpfTypeName"/>，便于插件直接提供已组装好的视图。</summary>
    public Func<object>? ContentFactory { get; set; }

    /// <summary>贡献该面板的插件 Id（宿主内置面板为空）。</summary>
    public string? PluginId { get; set; }

    /// <summary>
    /// 面板组名。菜单用 <c>pane-group:&lt;组名&gt;</c> 指向本属性时，
    /// 一次点击会打开该组下全部面板，用于「一屏多区」的整体工作台。
    /// </summary>
    public string? GroupName { get; set; }
}

/// <summary>
/// 停靠组件 VM 与 View 的类型映射（沿用 WhTech的 DockInfo 设计，
/// 用于以「ViewModel 类型 → View 类型」方式注册面板模板）。
/// </summary>
public class DockInfo
{
    /// <summary>停靠组件 View 类型。</summary>
    public Type ViewType { get; set; } = typeof(object);

    /// <summary>停靠组件 ViewModel 类型。</summary>
    public Type ViewModelType { get; set; } = typeof(object);

    public DockInfo()
    {
    }

    public DockInfo(Type viewType, Type viewModelType)
    {
        ViewType = viewType;
        ViewModelType = viewModelType;
    }
}

/// <summary>
/// 视图菜单项：用于在「视图」菜单中显示/隐藏已注册的停靠面板。
/// </summary>
public class ViewMenuItem
{
    public string Header { get; set; } = string.Empty;
}

/// <summary>
/// 面板图标类型（可选的图片图标，用于兼容需要位图的场景）。
/// </summary>
public sealed class PaneIcon
{
    public ImageSource? Source { get; init; }

    /// <summary>MaterialDesign PackIcon 的 Kind 名称（推荐）。</summary>
    public string? Kind { get; init; }
}
