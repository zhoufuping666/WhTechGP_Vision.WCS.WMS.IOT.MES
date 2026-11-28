using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>任务模板 → 执行器（左侧 JOB 分组树 + 右侧列表）。</summary>
public partial class ExecutorView : UserControl
{
    private bool _loaded;

    public ExecutorView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is ExecutorViewModel vm)
            await vm.InitializeAsync();
    }
}
