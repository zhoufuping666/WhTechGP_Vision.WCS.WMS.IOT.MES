using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Iot.ViewModels;

namespace WhTechGP.Plugins.Iot.Views;

public partial class IotHomeView : UserControl
{
    private bool _loaded;

    public IotHomeView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is IotHomeViewModel vm)
            await vm.RefreshAsync();
    }
}
