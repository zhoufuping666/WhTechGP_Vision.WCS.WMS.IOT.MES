using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>四向车AGV → RcsCarHandle。</summary>
public partial class RcsCarHandleView : UserControl
{
    private bool _loaded;

    public RcsCarHandleView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // 停靠面板切换 Tab 会反复触发 Loaded，只在首次真正拉数据
        if (_loaded) return;
        _loaded = true;

        if (DataContext is RcsCarHandleViewModel vm)
            await vm.InitializeAsync();
    }
}
