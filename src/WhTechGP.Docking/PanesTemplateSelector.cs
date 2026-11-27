using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using WhTechGP.Docking.ViewModels;

namespace WhTechGP.Docking;

/// <summary>
/// 面板模板选择器（融合 WhTech的 PanesTemplateSelector 思路并增强）：
/// 1）优先按面板自身的 <see cref="PaneViewModel.ViewType"/> 创建视图（支持 DI 组装好的内容）；
/// 2）其次按工作区注册的 DockInfo（VM 类型 → View 类型）映射创建；
/// 3）最后回退到通用内容模板，直接呈现 <see cref="PaneViewModel.Content"/>。
/// </summary>
public class PanesTemplateSelector : DataTemplateSelector
{
    /// <summary>工作区 VM（由宿主注入，用于查找 DockInfo 映射）。</summary>
    public DockWorkspaceViewModel? Workspace { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container)
    {
        if (item is not PaneViewModel pane)
            return base.SelectTemplate(item, container);

        var viewType = pane.ViewType;

        if (viewType is null)
        {
            var workspace = Workspace ?? FindWorkspace(container);
            var info = workspace?.DockInfos.FirstOrDefault(d => d.ViewModelType == item.GetType());
            if (info is not null)
                viewType = info.ViewType;
        }

        if (viewType is not null)
            return CreateTemplate(viewType);

        // 回退：内容模板
        if (pane.Content is not null)
            return CreateContentTemplate();

        return base.SelectTemplate(item, container);
    }

    private static DataTemplate CreateTemplate(Type viewType)
    {
        var factory = new FrameworkElementFactory(viewType);
        return new DataTemplate { VisualTree = factory };
    }

    private static DataTemplate CreateContentTemplate()
    {
        var factory = new FrameworkElementFactory(typeof(ContentControl));
        factory.SetBinding(ContentControl.ContentProperty, new Binding(nameof(PaneViewModel.Content)));
        factory.SetValue(Control.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        factory.SetValue(Control.VerticalAlignmentProperty, VerticalAlignment.Stretch);
        return new DataTemplate { VisualTree = factory };
    }

    /// <summary>
    /// 从容器沿视觉树向上查找 DockingManager，取其 DataContext 作为工作区 VM
    /// （DataTemplateSelector 不是依赖对象，无法直接绑定）。
    /// </summary>
    private static DockWorkspaceViewModel? FindWorkspace(DependencyObject? container)
    {
        var current = container;
        while (current is not null)
        {
            if (current is AvalonDock.DockingManager manager)
                return manager.DataContext as DockWorkspaceViewModel;

            current = System.Windows.Media.VisualTreeHelper.GetParent(current);
        }

        return System.Windows.Application.Current?.MainWindow?.DataContext as DockWorkspaceViewModel;
    }
}
