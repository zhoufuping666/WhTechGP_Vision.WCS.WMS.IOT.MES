using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using AvalonDock;
using AvalonDock.Layout;
using AvalonDock.Layout.Serialization;
using AvalonDock.Themes;
using CommunityToolkit.Mvvm.ComponentModel;
using WhTechGP.Docking.ViewModels;

namespace WhTechGP.Docking;

/// <summary>
/// 工作区 VM（融合并升级 WhTech的 WorkspaceVm）。
/// 负责管理文档型面板与可停靠面板、活动文档、视图菜单，以及 AvalonDock 布局的保存/加载/重置。
/// </summary>
public partial class DockWorkspaceViewModel : ObservableObject
{
    private PaneViewModel? _activeDocument;
    private Theme? _avalonDockTheme;
    private double _fontSize = 13d;
    private string _layoutFilePath = string.Empty;
    private bool _autoRestoreLayout = true;
    private bool _autoSaveLayout = true;
    private DockingManager? _dockingManager;
    private bool _isActive;

    public DockWorkspaceViewModel(string workspaceName)
    {
        if (string.IsNullOrWhiteSpace(workspaceName))
            throw new ArgumentException("工作区名称不能为空", nameof(workspaceName));

        WorkspaceName = workspaceName;
        Documents = new ObservableCollection<PaneViewModel>();
        Anchorables = new ObservableCollection<PaneViewModel>();
        DockInfos = new ObservableCollection<DockInfo>();
        Panes = new ObservableCollection<PaneViewModel>();
        AvalonDockTheme = new GenericTheme();
    }

    /// <summary>工作区名称（同时用于区分不同的布局文件）。</summary>
    public string WorkspaceName { get; }

    /// <summary>文档型面板集合。</summary>
    public ObservableCollection<PaneViewModel> Documents { get; }

    /// <summary>可停靠面板集合。</summary>
    public ObservableCollection<PaneViewModel> Anchorables { get; }

    /// <summary>VM→View 类型映射（兼容 WhTech的 DockInfo 注册方式）。</summary>
    public ObservableCollection<DockInfo> DockInfos { get; }

    /// <summary>已注册的全部面板（供「视图」菜单使用）。</summary>
    public ObservableCollection<PaneViewModel> Panes { get; }

    /// <summary>布局文件路径（由宿主在初始化时指定）。</summary>
    public string LayoutFilePath
    {
        get => _layoutFilePath;
        set => SetProperty(ref _layoutFilePath, value);
    }

    /// <summary>停靠区域主题。</summary>
    public Theme? AvalonDockTheme
    {
        get => _avalonDockTheme;
        set => SetProperty(ref _avalonDockTheme, value);
    }

    /// <summary>标题/内容字号。</summary>
    public double FontSize
    {
        get => _fontSize;
        set => SetProperty(ref _fontSize, value);
    }

    /// <summary>控件加载时是否自动恢复上次保存的布局（可由 appsettings 的 App:AutoRestoreLayout 控制）。</summary>
    public bool AutoRestoreLayout
    {
        get => _autoRestoreLayout;
        set => SetProperty(ref _autoRestoreLayout, value);
    }

    /// <summary>控件卸载时是否自动保存布局（可由 appsettings 的 App:AutoSaveLayout 控制）。</summary>
    public bool AutoSaveLayout
    {
        get => _autoSaveLayout;
        set => SetProperty(ref _autoSaveLayout, value);
    }

    /// <summary>当前 DockingManager 是否为活动控件。</summary>
    public bool IsActive
    {
        get => _isActive;
        private set => SetProperty(ref _isActive, value);
    }

    /// <summary>活动文档。</summary>
    public PaneViewModel? ActiveDocument
    {
        get => _activeDocument;
        set
        {
            if (!SetProperty(ref _activeDocument, value)) return;
            if (value is not null)
            {
                value.IsActive = true;
                value.IsSelected = true;
            }

            ActiveDocumentChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>活动文档变化事件。</summary>
    public event EventHandler? ActiveDocumentChanged;

    /// <summary>面板被打开（首次加入工作区）。</summary>
    public event EventHandler<PaneViewModel>? PaneOpened;

    /// <summary>面板被关闭。</summary>
    public event EventHandler<PaneViewModel>? PaneClosed;

    #region 关联 DockingManager

    /// <summary>由 <see cref="Behaviors.DockingManagerBehavior"/> 在控件加载时调用。</summary>
    public void Attach(DockingManager dockingManager)
    {
        _dockingManager = dockingManager;
        IsActive = true;
    }

    /// <summary>由 <see cref="Behaviors.DockingManagerBehavior"/> 在控件卸载时调用。</summary>
    public void Detach()
    {
        IsActive = false;
        _dockingManager = null;
    }

    /// <summary>获取当前关联的 DockingManager。</summary>
    public DockingManager? DockingManager => _dockingManager;

    #endregion

    #region 面板管理

    /// <summary>批量导入面板。</summary>
    public void LoadPanes(IEnumerable<PaneViewModel> panes)
    {
        if (panes is null) return;
        foreach (var pane in panes) LoadPane(pane);
    }

    /// <summary>导入单个面板（文档加入 Documents，可停靠面板加入 Anchorables）。</summary>
    public void LoadPane(PaneViewModel pane)
    {
        pane.PropertyChanged -= OnPanePropertyChanged;
        pane.PropertyChanged += OnPanePropertyChanged;

        if (!Panes.Contains(pane))
            Panes.Add(pane);

        if (!pane.IsClosed)
        {
            if (pane is DocumentPaneViewModel)
            {
                if (!Documents.Contains(pane))
                {
                    Documents.Add(pane);
                    PaneOpened?.Invoke(this, pane);
                }
            }
            else if (pane is AnchorablePaneViewModel)
            {
                if (!Anchorables.Contains(pane))
                {
                    Anchorables.Add(pane);
                    PaneOpened?.Invoke(this, pane);
                }
            }
        }
    }

    /// <summary>从工作区移除面板（同时从文档/停靠集合移除）。</summary>
    public void UnloadPane(PaneViewModel pane)
    {
        pane.PropertyChanged -= OnPanePropertyChanged;
        Documents.Remove(pane);
        Anchorables.Remove(pane);
        Panes.Remove(pane);
        PaneClosed?.Invoke(this, pane);
    }

    private void OnPanePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not PaneViewModel pane) return;

        if (e.PropertyName == nameof(PaneViewModel.IsClosed))
        {
            if (pane.IsClosed)
            {
                Documents.Remove(pane);
                Anchorables.Remove(pane);
                PaneClosed?.Invoke(this, pane);
            }
            else
            {
                LoadPane(pane);
            }
        }
        else if (e.PropertyName == nameof(PaneViewModel.IsActive) && pane.IsActive && pane is DocumentPaneViewModel)
        {
            if (!ReferenceEquals(ActiveDocument, pane))
                ActiveDocument = pane;
        }
    }

    /// <summary>按 ContentId 查找面板。</summary>
    public PaneViewModel? FindPane(string contentId)
        => Panes.FirstOrDefault(p => string.Equals(p.ContentId, contentId, StringComparison.OrdinalIgnoreCase));

    /// <summary>激活（显示并聚焦）指定面板。</summary>
    public void Activate(PaneViewModel pane)
    {
        if (pane.IsClosed)
            pane.Reopen();
        else
            LoadPane(pane);

        pane.IsVisible = true;

        if (pane is DocumentPaneViewModel)
        {
            ActiveDocument = pane;
        }
        else
        {
            // 可停靠面板：提升为当前活动内容，使其从自动隐藏状态展开
            foreach (var other in Anchorables)
                if (!ReferenceEquals(other, pane))
                    other.IsActive = false;

            pane.IsActive = true;
            pane.IsSelected = true;
        }
    }

    /// <summary>显示或隐藏可停靠面板（视图菜单用）。</summary>
    public void Toggle(PaneViewModel pane)
    {
        if (pane is DocumentPaneViewModel)
        {
            Activate(pane);
            return;
        }

        if (pane.IsVisible && !pane.IsClosed)
        {
            pane.IsVisible = false;
        }
        else
        {
            Activate(pane);
        }
    }

    /// <summary>关闭指定插件贡献的全部面板（插件禁用/卸载时使用）。</summary>
    public void ClosePanesOfPlugin(string pluginId)
    {
        foreach (var pane in Panes
                     .Where(p => string.Equals(p.PluginId, pluginId, StringComparison.OrdinalIgnoreCase))
                     .ToList())
        {
            UnloadPane(pane);
        }
    }

    /// <summary>关闭全部文档。</summary>
    public void CloseAllDocuments()
    {
        foreach (var doc in Documents.ToList())
        {
            doc.PropertyChanged -= OnPanePropertyChanged;
            doc.IsClosed = true;
        }

        Documents.Clear();
        ActiveDocument = null;
    }

    /// <summary>注册 VM→View 类型映射。</summary>
    public void RegisterDockInfo(Type viewModelType, Type viewType)
    {
        if (DockInfos.Any(d => d.ViewModelType == viewModelType)) return;
        DockInfos.Add(new DockInfo(viewType, viewModelType));
    }

    #endregion

    #region 布局持久化

    /// <summary>是否存在已保存的布局文件。</summary>
    public bool HasSavedLayout => !string.IsNullOrWhiteSpace(LayoutFilePath) && File.Exists(LayoutFilePath);

    /// <summary>保存当前布局到 <see cref="LayoutFilePath"/>。</summary>
    public bool SaveLayout()
    {
        if (_dockingManager is null || string.IsNullOrWhiteSpace(LayoutFilePath)) return false;

        try
        {
            var dir = Path.GetDirectoryName(LayoutFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var serializer = new XmlLayoutSerializer(_dockingManager);
            serializer.Serialize(LayoutFilePath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 从 <see cref="LayoutFilePath"/> 恢复布局。
    /// 布局中已不存在的面板（例如插件被禁用）会被自动丢弃。
    /// </summary>
    public bool LoadLayout()
    {
        if (_dockingManager is null || string.IsNullOrWhiteSpace(LayoutFilePath) || !File.Exists(LayoutFilePath))
            return false;

        try
        {
            var serializer = new XmlLayoutSerializer(_dockingManager);
            serializer.LayoutSerializationCallback += (_, e) =>
            {
                var contentId = e.Model switch
                {
                    LayoutAnchorable anchorable => anchorable.ContentId,
                    LayoutDocument document => document.ContentId,
                    _ => null,
                };

                // 面板已不存在（例如插件被卸载/禁用）时丢弃该布局项
                if (!string.IsNullOrWhiteSpace(contentId) && FindPane(contentId) is null)
                    e.Cancel = true;
            };
            serializer.Deserialize(LayoutFilePath);
            NormalizeLayout();
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 统一停靠布局的视觉约定：关闭所有文档面板自带的页签条。
    /// 文档页签由宿主 MainWindow 的 TagsView 统一承载，AvalonDock 再画一条会出现「两条标签栏」。
    /// 由于 <c>ShowHeader</c> 不参与布局序列化，已保存的布局会覆盖 XAML 里的
    /// <c>ShowHeader="False"</c>，所以每次反序列化后都要重新压一遍。
    /// </summary>
    public void NormalizeLayout()
    {
        if (_dockingManager?.Layout is null) return;

        foreach (var pane in _dockingManager.Layout.Descendents().OfType<LayoutDocumentPane>())
            pane.ShowHeader = false;
    }

    /// <summary>删除已保存的布局文件（下次启动使用默认布局）。</summary>
    public bool ResetLayout()
    {
        if (string.IsNullOrWhiteSpace(LayoutFilePath)) return false;

        try
        {
            if (File.Exists(LayoutFilePath))
            {
                File.Delete(LayoutFilePath);
                return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    #endregion
}
