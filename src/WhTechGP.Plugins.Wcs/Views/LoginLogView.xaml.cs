using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>日志管理 → 登录日志。</summary>
public partial class LoginLogView : UserControl
{
    private bool _loaded;

    public LoginLogView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // 停靠面板切换 Tab 会反复触发 Loaded，只在首次真正拉数据
        if (_loaded) return;
        _loaded = true;

        if (DataContext is LoginLogViewModel vm)
            await vm.InitializeAsync();
    }
}
