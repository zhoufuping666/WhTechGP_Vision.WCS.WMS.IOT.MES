using System.Windows.Controls;
using WhTechGP.Application.ViewModels;

namespace WhTechGP.Presentation.Views;

/// <summary>
/// 数据库备份与恢复页。
/// </summary>
public partial class BackupView : UserControl
{
    public BackupView(BackupViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += (_, _) => viewModel.InitializeCommand.Execute(null);
    }
}
