using System.Windows.Controls;
using WhTechGP.Application.ViewModels;

namespace WhTechGP.Presentation.Views;

/// <summary>
/// 日志查看页。
/// </summary>
public partial class LogViewerView : UserControl
{
    public LogViewerView(LogViewerViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
