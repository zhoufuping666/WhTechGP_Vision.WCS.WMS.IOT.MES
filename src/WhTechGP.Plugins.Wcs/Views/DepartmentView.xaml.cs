using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>系统管理 → 部门管理（左侧货主树 + 右侧列表）。</summary>
public partial class DepartmentView : UserControl
{
    private bool _loaded;

    public DepartmentView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is DepartmentViewModel vm)
            await vm.InitializeAsync();
    }

    /// <summary>
    /// TreeView.SelectedItem 是只读的，没法直接双向绑定到 ViewModel；
    /// 这里在选中变化时手工回写，走 OnSelectedNodeChanged 触发的重新查询。
    /// </summary>
    private void Tree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (DataContext is DepartmentViewModel vm && e.NewValue is DepartmentNode node)
            vm.SelectedNode = node;
    }
}
