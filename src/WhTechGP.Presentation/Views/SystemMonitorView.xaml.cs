using System.Windows.Controls;

namespace WhTechGP.Presentation.Views;

/// <summary>
/// 系统监控中心：健康检查 / 后台任务 / 告警 / 运行配置。
/// </summary>
public partial class SystemMonitorView : UserControl
{
    public SystemMonitorView()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            if (DataContext is WhTechGP.Application.ViewModels.SystemMonitorViewModel vm)
                await vm.RefreshCommand.ExecuteAsync(null);
        };
        Unloaded += (_, _) =>
        {
            if (DataContext is WhTechGP.Application.ViewModels.SystemMonitorViewModel vm)
                vm.Dispose();
        };
    }
}
