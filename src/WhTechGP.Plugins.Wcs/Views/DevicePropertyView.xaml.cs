using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>设备管理 → 设备属性（设备控制中心 + 数据通信监控 + 数据管理）。</summary>
public partial class DevicePropertyView : UserControl
{
    private bool _loaded;

    public DevicePropertyView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is DevicePropertyViewModel vm)
            await vm.InitializeAsync();
    }
}
