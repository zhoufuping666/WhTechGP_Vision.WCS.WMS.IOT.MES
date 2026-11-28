using System.Windows;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>
/// 批量新增库位弹窗（堆垛机库位 / 四向车库位）。
/// </summary>
public partial class BatchLocationDialog : Window
{
    public BatchLocationDialog(BatchLocationViewModel viewModel)
    {
        InitializeComponent();

        DataContext = viewModel;

        viewModel.RequestClose += (_, _) =>
        {
            // 只有真正写库成功才回 true，库位页据此决定是否刷新列表
            DialogResult = viewModel.Success;
            Close();
        };

        Loaded += async (_, _) => await viewModel.InitializeAsync();
    }
}
