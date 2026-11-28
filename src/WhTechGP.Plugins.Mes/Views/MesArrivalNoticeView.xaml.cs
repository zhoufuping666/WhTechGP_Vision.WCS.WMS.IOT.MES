using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Mes.ViewModels;

namespace WhTechGP.Plugins.Mes.Views;

public partial class MesArrivalNoticeView : UserControl
{
    private bool _loaded;

    public MesArrivalNoticeView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is MesArrivalNoticeViewModel vm)
            await vm.InitializeAsync();
    }
}
