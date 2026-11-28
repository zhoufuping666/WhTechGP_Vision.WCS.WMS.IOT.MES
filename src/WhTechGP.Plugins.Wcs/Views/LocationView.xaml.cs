using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>仓库设置 → 库位设置。</summary>
public partial class LocationView : UserControl
{
    private bool _loaded;

    public LocationView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is LocationViewModel vm)
            await vm.InitializeAsync();
    }
}
