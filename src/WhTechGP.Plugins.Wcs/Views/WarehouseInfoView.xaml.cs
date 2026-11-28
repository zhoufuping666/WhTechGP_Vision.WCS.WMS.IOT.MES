using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>仓库设置 → 仓库信息。</summary>
public partial class WarehouseInfoView : UserControl
{
    public WarehouseInfoView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, System.Windows.RoutedEventArgs e)
    {
        // 停靠面板切换 Tab 会反复触发 Loaded，只在首次拉数据
        if (_loaded) return;
        _loaded = true;

        if (DataContext is WarehouseInfoViewModel vm)
            await vm.InitializeAsync();
    }

    private bool _loaded;
}
