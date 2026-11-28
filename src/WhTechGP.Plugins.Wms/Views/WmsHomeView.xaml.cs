using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wms.ViewModels;

namespace WhTechGP.Plugins.Wms.Views;

/// <summary>WMS 首页看板。</summary>
public partial class WmsHomeView : UserControl
{
    private bool _loaded;

    public WmsHomeView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is WmsHomeViewModel vm)
            await vm.RefreshAsync();
    }
}
