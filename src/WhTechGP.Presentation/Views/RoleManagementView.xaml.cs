using System.Windows.Controls;
using WhTechGP.Application.ViewModels;

namespace WhTechGP.Presentation.Views;

/// <summary>
/// 角色与权限管理页。
/// </summary>
public partial class RoleManagementView : UserControl
{
    public RoleManagementView()
    {
        InitializeComponent();

        Loaded += async (_, _) =>
        {
            if (DataContext is RoleManagementViewModel vm)
                await vm.LoadCommand.ExecuteAsync(null);
        };
    }
}
