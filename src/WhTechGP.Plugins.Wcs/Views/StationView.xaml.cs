using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>仓库设置 → 站台设置。</summary>
public partial class StationView : UserControl
{
    private bool _loaded;

    public StationView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is StationViewModel vm)
            await vm.InitializeAsync();
    }
}
