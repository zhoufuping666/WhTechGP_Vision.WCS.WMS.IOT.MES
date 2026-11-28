using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>
/// WCS 首页看板。
/// <para>
/// 首次加载放在 Loaded 里而不是 ViewModel 构造函数：构造函数里拿不到已完成的
/// Dispatcher 上下文，且宿主在自检（--selfcheck）时会构造所有界面，
/// 在那里同步打库会拖慢自检并可能死锁（宿主已明确禁止在 UI 线程用 GetAwaiter().GetResult()）。
/// </para>
/// </summary>
public partial class WcsHomeView : UserControl
{
    private bool _loaded;

    public WcsHomeView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // 停靠面板切换时会反复触发 Loaded，只在首次真正拉数据
        if (_loaded) return;
        _loaded = true;

        if (DataContext is WcsHomeViewModel vm)
            await vm.RefreshAsync();
    }
}
