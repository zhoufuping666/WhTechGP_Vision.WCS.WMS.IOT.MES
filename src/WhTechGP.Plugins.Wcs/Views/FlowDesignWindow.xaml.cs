using System.Windows;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>
/// 仓库「流程设计」弹窗（只读展示当前配置的执行链路）。
/// </summary>
public partial class FlowDesignWindow : Window
{
    public FlowDesignWindow(FlowDesignViewModel viewModel)
    {
        InitializeComponent();

        DataContext = viewModel;

        viewModel.RequestClose += (_, _) =>
        {
            DialogResult = true;
            Close();
        };

        // 节点与摘要都在 Loaded 里拉：仓库页会在 ShowDialog 之前显式调一次 InitializeCommand，
        // 这里再调一次是幂等的（每次重建集合），保证单独构造窗口时也能看到内容。
        Loaded += async (_, _) => await viewModel.InitializeAsync();
    }
}
