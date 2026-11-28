using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Iot.ViewModels;

namespace WhTechGP.Plugins.Iot.Views;

public partial class IotPluginConfigView : UserControl
{
    private bool _loaded;

    public IotPluginConfigView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is IotPluginConfigViewModel vm)
            await vm.InitializeAsync();
    }
}
