using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>库位一览：按仓库/巷道/层筛选，以网格呈现库位库存状态。</summary>
public partial class LocationMapView : UserControl
{
    private bool _loaded;

    public LocationMapView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is LocationMapViewModel vm)
            await vm.RefreshAsync();
    }
}
