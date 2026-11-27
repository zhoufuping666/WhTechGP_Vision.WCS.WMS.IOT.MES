using System.Windows;
using AvalonDock;
using WhTechGP.Docking.ViewModels;
using Microsoft.Xaml.Behaviors;

namespace WhTechGP.Docking.Behaviors;

/// <summary>
/// DockingManager 附加行为（融合 WhTech的 DockingManagerBehavior）：
/// 1）控件加载时把工作区 VM 与控件互相关联，并恢复上次的停靠布局；
/// 2）控件卸载时自动保存布局，保证下次启动还原；
/// 3）同步 AvalonDock 主题。
/// </summary>
public class DockingManagerBehavior : Behavior<DockingManager>
{
    /// <summary>是否在卸载时自动保存布局。</summary>
    public static readonly DependencyProperty AutoSaveProperty = DependencyProperty.Register(
        nameof(AutoSave), typeof(bool), typeof(DockingManagerBehavior), new PropertyMetadata(true));

    public bool AutoSave
    {
        get => (bool)GetValue(AutoSaveProperty);
        set => SetValue(AutoSaveProperty, value);
    }

    /// <summary>是否在控件加载时自动恢复布局。</summary>
    public static readonly DependencyProperty AutoRestoreProperty = DependencyProperty.Register(
        nameof(AutoRestore), typeof(bool), typeof(DockingManagerBehavior), new PropertyMetadata(true));

    public bool AutoRestore
    {
        get => (bool)GetValue(AutoRestoreProperty);
        set => SetValue(AutoRestoreProperty, value);
    }

    private DockWorkspaceViewModel? _workspace;

    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject.Loaded -= OnLoaded;
        AssociatedObject.Unloaded -= OnUnloaded;
        AssociatedObject.Loaded += OnLoaded;
        AssociatedObject.Unloaded += OnUnloaded;
    }

    protected override void OnDetaching()
    {
        AssociatedObject.Loaded -= OnLoaded;
        AssociatedObject.Unloaded -= OnUnloaded;
        base.OnDetaching();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (AssociatedObject.DataContext is not DockWorkspaceViewModel workspace) return;

        _workspace = workspace;
        workspace.Attach(AssociatedObject);

        if (AutoRestore && workspace.AutoRestoreLayout)
            workspace.LoadLayout();

        // 无论有没有恢复布局，都统一压一遍视觉约定（主要是关掉文档面板自带页签条）
        workspace.NormalizeLayout();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_workspace is null) return;

        if (AutoSave && _workspace.AutoSaveLayout)
            _workspace.SaveLayout();

        _workspace.Detach();
        _workspace = null;
    }
}
