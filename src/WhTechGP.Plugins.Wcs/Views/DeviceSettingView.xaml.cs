using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>设备管理 → 设备设置。</summary>
public partial class DeviceSettingView : UserControl
{
    private bool _loaded;

    public DeviceSettingView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is DeviceSettingViewModel vm)
            await vm.InitializeAsync();
    }
}
