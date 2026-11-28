using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>仓库设置 → 楼层设置。</summary>
public partial class FloorView : UserControl
{
    private bool _loaded;

    public FloorView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is FloorViewModel vm)
            await vm.InitializeAsync();
    }
}
