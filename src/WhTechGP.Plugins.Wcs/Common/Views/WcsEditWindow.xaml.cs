using System.Windows;
using System.Windows.Controls;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Wcs.Common.Views;

/// <summary>
/// 通用新增 / 编辑弹窗。
/// <para>
/// 同一份 XAML 服务全部 WCS 维护类页面（40+ 个），表单控件按字段定义的
/// <see cref="WcsEditorKind"/> 在运行时选择，避免每个页面各写一份弹窗。
/// </para>
/// </summary>
public partial class WcsEditWindow : Window
{
    private readonly WcsEditViewModelBase _viewModel;

    public WcsEditWindow(WcsEditViewModelBase viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel;
        DataContext = viewModel;

        viewModel.RequestClose += (_, _) =>
        {
            // 只有真正保存成功才把 DialogResult 设为 true，调用方据此决定要不要刷新列表
            DialogResult = viewModel.Success;
        };

        Loaded += async (_, _) =>
        {
            await viewModel.InitializeAsync();
            ApplyEditorKinds();
        };
    }

    /// <summary>
    /// 按字段类型切换输入控件。放在代码后置而不是 XAML 触发器里：
    /// 一个字段有三个互斥控件，用 DataTrigger 需要写两组（整数/小数也要走 TextBox），
    /// 逻辑在 C# 里表达更直白，也不会因为触发器优先级问题出现「两个控件同时可见」。
    /// </summary>
    private void ApplyEditorKinds()
    {
        foreach (var item in _viewModel.Items)
        {
            var container = FindFieldTemplate(item);
            if (container is null) continue;

            var combo = FindChild<ComboBox>(container, "OptionCombo");
            var check = FindChild<CheckBox>(container, "BoolCheck");
            var checkText = FindChild<TextBlock>(container, "BoolText");
            var textBox = FindDirectTextBox(container);

            var useCombo = item.Field.Editor is WcsEditorKind.Combo or WcsEditorKind.Lookup;
            var useCheck = item.Field.Editor is WcsEditorKind.Boolean;

            if (combo is not null) combo.Visibility = useCombo ? Visibility.Visible : Visibility.Collapsed;
            if (check is not null) check.Visibility = useCheck ? Visibility.Visible : Visibility.Collapsed;
            if (checkText is not null) checkText.Visibility = useCheck ? Visibility.Visible : Visibility.Collapsed;
            if (textBox is not null) textBox.Visibility = useCombo || useCheck ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private ContentPresenter? FindFieldTemplate(WcsEditFieldItem item)
    {
        if (ItemsHost is null) return null;

        foreach (var element in EnumerateVisualTree(ItemsHost))
        {
            if (element is ContentPresenter presenter && ReferenceEquals(presenter.Content, item))
                return presenter;
        }

        return null;
    }

    private static System.Windows.Controls.TextBox? FindDirectTextBox(DependencyObject root)
        => EnumerateVisualTree(root).OfType<System.Windows.Controls.TextBox>().FirstOrDefault();

    private static T? FindChild<T>(DependencyObject root, string name) where T : FrameworkElement
        => EnumerateVisualTree(root).OfType<T>().FirstOrDefault(e => e.Name == name);

    private static IEnumerable<DependencyObject> EnumerateVisualTree(DependencyObject root)
    {
        var count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);

        for (var i = 0; i < count; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            yield return child;

            foreach (var descendant in EnumerateVisualTree(child))
                yield return descendant;
        }
    }
}
