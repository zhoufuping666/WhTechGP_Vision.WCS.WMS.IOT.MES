using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Mes.ViewModels;

namespace WhTechGP.Plugins.Mes.Views;

public partial class MesMachineryTypeView : UserControl
{
    private bool _loaded;

    public MesMachineryTypeView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is MesMachineryTypeViewModel vm)
            await vm.InitializeAsync();
    }
}
