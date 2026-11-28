using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>仓库设置 → 巷道设置。</summary>
public partial class AisleView : UserControl
{
    private bool _loaded;

    public AisleView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is AisleViewModel vm)
            await vm.InitializeAsync();
    }
}
