using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wms.ViewModels;

namespace WhTechGP.Plugins.Wms.Views;

public partial class WmsWarehouseView : UserControl
{
    private bool _loaded;

    public WmsWarehouseView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is WmsWarehouseViewModel vm)
            await vm.InitializeAsync();
    }
}
