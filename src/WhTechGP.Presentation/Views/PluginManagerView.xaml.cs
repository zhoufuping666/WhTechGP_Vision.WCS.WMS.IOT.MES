using System.Windows;
using System.Windows.Controls;
using WhTechGP.Application.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Presentation.Views;

/// <summary>
/// 插件管理视图：展示插件清单并支持启用/禁用、重新初始化与重启。
/// </summary>
public partial class PluginManagerView : UserControl
{
    public PluginManagerView()
    {
        InitializeComponent();

        if (System.Windows.Application.Current is App app)
        {
            DataContext = app.ServiceProvider.GetRequiredService<PluginManagerViewModel>();
        }
    }

    /// <summary>
    /// 插件启停开关的唯一入口。
    /// <para>
    /// 之所以不用 Command 而用 Click：<c>Click</c> 只在用户交互时触发，
    /// 程序化改 <c>IsChecked</c>（重绘、虚拟化回收、绑定回滚）不会触发，
    /// 从根上杜绝「渲染页面 = 改插件配置」。
    /// </para>
    /// </summary>
    private void PluginToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: PluginItemViewModel item }
            && DataContext is PluginManagerViewModel vm)
        {
            vm.TogglePlugin(item);
        }
    }
}
