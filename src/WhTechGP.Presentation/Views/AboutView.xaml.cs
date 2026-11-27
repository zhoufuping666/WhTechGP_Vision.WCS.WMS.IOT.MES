using System.Windows.Controls;
using WhTechGP.Application.ViewModels;

namespace WhTechGP.Presentation.Views;

/// <summary>
/// 关于视图。
/// </summary>
public partial class AboutView : UserControl
{
    public AboutView(AboutViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
