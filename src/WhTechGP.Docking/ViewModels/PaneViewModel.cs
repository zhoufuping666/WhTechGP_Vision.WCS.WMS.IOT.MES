using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace WhTechGP.Docking.ViewModels;

/// <summary>
/// 停靠面板基类 VM（融合 WhTech的 PaneVm 设计）。
/// 承载标题、图标、内容、可见性与激活状态，并供 AvalonDock 布局序列化使用。
/// </summary>
public abstract class PaneViewModel : ObservableObject
{
    private string _contentId = string.Empty;
    private string _title = string.Empty;
    private string? _titleToolTip;
    private string? _iconKind;
    private ImageSource? _iconSource;
    private object? _content;
    private Type? _viewType;
    private bool _isVisible = true;
    private bool _isSelected;
    private bool _isActive;
    private bool _isClosed;
    private bool _canClose = true;
    private bool _canHide = true;
    private bool _canFloat = true;
    private bool _canDockAsTabbedDocument = true;
    private double _width = double.NaN;
    private double _height = double.NaN;
    private DockSide _side = DockSide.Left;
    private double? _preferredWidth;
    private double? _preferredHeight;
    private string? _pluginId;

    protected PaneViewModel()
    {
    }

    protected PaneViewModel(string contentId, string title)
    {
        _contentId = contentId;
        _title = title;
    }

    /// <summary>面板唯一标识，AvalonDock 布局序列化依赖此值还原面板。</summary>
    public string ContentId
    {
        get => _contentId;
        set => SetProperty(ref _contentId, value);
    }

    /// <summary>标题。</summary>
    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    /// <summary>标题提示（通常是完整标题）。</summary>
    public string? TitleToolTip
    {
        get => _titleToolTip;
        set => SetProperty(ref _titleToolTip, value);
    }

    /// <summary>
    /// 标题的本地化资源键。设置后可在语言切换时重新解析 <see cref="Title"/>，
    /// 未设置则标题保持创建时的固定值。
    /// </summary>
    public string? TitleKey { get; set; }

    /// <summary>MaterialDesign 图标 Kind。</summary>
    public string? IconKind
    {
        get => _iconKind;
        set => SetProperty(ref _iconKind, value);
    }

    /// <summary>图片图标（可选，优先级高于 IconKind）。</summary>
    public ImageSource? IconSource
    {
        get => _iconSource;
        set => SetProperty(ref _iconSource, value);
    }

    /// <summary>面板内容（已创建好的视图实例）。</summary>
    public object? Content
    {
        get => _content;
        set => SetProperty(ref _content, value);
    }

    /// <summary>
    /// 面板视图类型：设置后由 <see cref="PanesTemplateSelector"/> 按类型创建视图，
    /// 与 WhTech的 DockInfo（VM→View 映射）机制一致。
    /// </summary>
    public Type? ViewType
    {
        get => _viewType;
        set => SetProperty(ref _viewType, value);
    }

    public bool IsVisible
    {
        get => _isVisible;
        set => SetProperty(ref _isVisible, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public bool IsActive
    {
        get => _isActive;
        set => SetProperty(ref _isActive, value);
    }

    /// <summary>已被关闭（从工作区移除）。</summary>
    public bool IsClosed
    {
        get => _isClosed;
        internal set => SetProperty(ref _isClosed, value);
    }

    public bool CanClose
    {
        get => _canClose;
        set => SetProperty(ref _canClose, value);
    }

    public bool CanHide
    {
        get => _canHide;
        set => SetProperty(ref _canHide, value);
    }

    public bool CanFloat
    {
        get => _canFloat;
        set => SetProperty(ref _canFloat, value);
    }

    public bool CanDockAsTabbedDocument
    {
        get => _canDockAsTabbedDocument;
        set => SetProperty(ref _canDockAsTabbedDocument, value);
    }

    public double Width
    {
        get => _width;
        set => SetProperty(ref _width, value);
    }

    public double Height
    {
        get => _height;
        set => SetProperty(ref _height, value);
    }

    /// <summary>可停靠面板默认方位。</summary>
    public DockSide Side
    {
        get => _side;
        set => SetProperty(ref _side, value);
    }

    /// <summary>可停靠面板首选宽度。</summary>
    public double? PreferredWidth
    {
        get => _preferredWidth;
        set => SetProperty(ref _preferredWidth, value);
    }

    /// <summary>可停靠面板首选高度。</summary>
    public double? PreferredHeight
    {
        get => _preferredHeight;
        set => SetProperty(ref _preferredHeight, value);
    }

    /// <summary>贡献该面板的插件 Id。</summary>
    public string? PluginId
    {
        get => _pluginId;
        set => SetProperty(ref _pluginId, value);
    }

    /// <summary>附加业务数据（例如对应的菜单项）。</summary>
    public object? Tag { get; set; }

    private IRelayCommand? _closeCommand;

    /// <summary>关闭命令（AvalonDock 关闭按钮绑定）。</summary>
    public ICommand CloseCommand => _closeCommand ??= new RelayCommand(Close);

    /// <summary>关闭面板。</summary>
    public virtual void Close()
    {
        IsClosed = true;
    }

    /// <summary>重新打开（关闭后再次显示）。</summary>
    public virtual void Reopen()
    {
        IsClosed = false;
    }
}
