using System.Windows;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>库位日志弹窗。</summary>
public partial class LocationLogDialog : Window
{
    public LocationLogDialog(LocationLogDialogViewModel viewModel)
    {
        InitializeComponent();

        DataContext = viewModel;

        viewModel.RequestClose += (_, _) =>
        {
            DialogResult = true;
            Close();
        };

        Loaded += async (_, _) => await viewModel.InitializeAsync();
    }
}
