using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Iot.ViewModels;

namespace WhTechGP.Plugins.Iot.Views;

public partial class IotDeviceGroupView : UserControl
{
    private bool _loaded;

    public IotDeviceGroupView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is IotDeviceGroupViewModel vm)
            await vm.InitializeAsync();
    }
}
