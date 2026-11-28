using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wms.ViewModels;

namespace WhTechGP.Plugins.Wms.Views;

public partial class WmsInventoryHistoryView : UserControl
{
    private bool _loaded;

    public WmsInventoryHistoryView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is WmsInventoryHistoryViewModel vm)
            await vm.InitializeAsync();
    }
}
