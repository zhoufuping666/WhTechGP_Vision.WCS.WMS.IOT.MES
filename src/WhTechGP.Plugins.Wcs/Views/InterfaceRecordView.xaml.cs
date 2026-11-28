using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>任务监控 → 接口记录。</summary>
public partial class InterfaceRecordView : UserControl
{
    private bool _loaded;

    public InterfaceRecordView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // 停靠面板切换 Tab 会反复触发 Loaded，只在首次真正拉数据
        if (_loaded) return;
        _loaded = true;

        if (DataContext is InterfaceRecordViewModel vm)
            await vm.InitializeAsync();
    }
}
