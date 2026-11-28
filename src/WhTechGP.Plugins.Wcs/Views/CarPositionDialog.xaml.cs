using System.Windows;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>
/// 「修改位置」弹窗。改动会立刻影响调度，因此弹窗里有醒目的风险提示，
/// 且保存时还要再过一次二次确认。
/// </summary>
public partial class CarPositionDialog : Window
{
    public CarPositionDialog(CarPositionViewModel viewModel)
    {
        InitializeComponent();

        DataContext = viewModel;

        viewModel.RequestClose += (_, _) =>
        {
            DialogResult = viewModel.Success;
            Close();
        };

        Loaded += async (_, _) => await viewModel.InitializeAsync();
    }
}
