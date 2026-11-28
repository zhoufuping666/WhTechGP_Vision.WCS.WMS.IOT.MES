using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>
/// 系统管理 → 字典管理。
/// <para>
/// 主从结构：上半部分是字典类型（通用 CRUD 视图），下半部分是选中类型下的明细。
/// 明细只做展示与删除，新增走 <see cref="DictDataDialog"/>——明细字段少但都要校验，
/// 复用通用 WcsCrudView 的字段定义体系反而更绕。
/// </para>
/// </summary>
public partial class DictView : UserControl
{
    private bool _loaded;

    public DictView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // 停靠面板切 Tab 会反复触发 Loaded，只在首次真正拉数据
        if (_loaded) return;
        _loaded = true;

        if (DataContext is DictViewModel vm)
            await vm.InitializeAsync();
    }
}
