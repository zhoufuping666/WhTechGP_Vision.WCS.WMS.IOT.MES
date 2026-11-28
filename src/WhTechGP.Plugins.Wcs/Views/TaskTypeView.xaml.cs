using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>任务模板 → 任务类型（顶部含内置类型快捷按钮）。</summary>
public partial class TaskTypeView : UserControl
{
    private bool _loaded;

    public TaskTypeView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is TaskTypeViewModel vm)
            await vm.InitializeAsync();
    }
}
