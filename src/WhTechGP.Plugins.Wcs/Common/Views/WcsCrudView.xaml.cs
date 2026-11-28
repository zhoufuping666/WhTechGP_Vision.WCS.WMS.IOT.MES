using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using WhTechGP.Application.Services;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Wcs.Common.Views;

/// <summary>
/// 通用 CRUD 列表页控件。
/// <para>
/// 列完全由 <c>GridFields</c> 在运行时生成——这样 39 个页面不需要各写一份几百行的
/// DataGrid XAML，字段增删也只改一处。生成顺序：
/// <list type="number">
/// <item>复选列（批量删除用，表头是三态全选框）。</item>
/// <item>字段列：布尔 / 状态字段 → 蓝色状态开关；其余 → 文本列。</item>
/// <item>行内操作列：有增删改权限时是「修改 / 删除」，只读页面（日志类）是「详细」。</item>
/// </list>
/// </para>
/// <para>
/// 语言切换的处理方式：整个列集合直接重建。早先是给每个列头元素单独挂
/// LanguageChanged 回调，但行内操作链接的文案、操作列要不要出现（日志页只显示「详细」）
/// 都依赖语言与权限，逐元素刷新覆盖不全，重建一次反而更简单也更容易验证。
/// </para>
/// </summary>
public partial class WcsCrudView : UserControl
{
    /// <summary>复选列宽（16 的复选框 + 两侧留白，与文档的表格一致）。</summary>
    private const double CheckColumnWidth = 48;

    /// <summary>行内操作列宽：刚好放下「修改 删除」两个链接。</summary>
    private const double ActionColumnWidth = 132;

    private readonly DataGrid? _grid;
    private INotifyPropertyChanged? _observedViewModel;
    private ILanguageService? _languageService;

    public WcsCrudView()
    {
        InitializeComponent();

        _grid = Grid;
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_observedViewModel is not null)
            _observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;

        _observedViewModel = e.NewValue as INotifyPropertyChanged;

        if (_observedViewModel is not null)
            _observedViewModel.PropertyChanged += OnViewModelPropertyChanged;

        // 列头与行内链接都是运行时生成的文本，宿主切语言时 XAML 的 lex:Loc 帮不上忙
        if (_languageService is not null)
            _languageService.LanguageChanged -= OnLanguageChanged;

        _languageService = WcsLanguageResolver.Resolve(e.NewValue);

        if (_languageService is not null)
            _languageService.LanguageChanged += OnLanguageChanged;

        RebuildColumns();
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => RebuildColumns();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // 字段集变化（页面重配字段）时需要重建列；纯文案变化由 lex:Loc 自己处理
        if (e.PropertyName is "GridFields" or "Fields")
            RebuildColumns();
    }

    private void RebuildColumns()
    {
        if (_grid is null || DataContext is null) return;

        // 通过反射取字段，避免把泛型参数写死在控件类型上
        var fieldsProperty = DataContext.GetType().GetProperty("GridFields");
        if (fieldsProperty?.GetValue(DataContext) is not System.Collections.IEnumerable fields) return;

        var fieldColumns = new List<DataGridColumn>();

        foreach (var item in fields)
        {
            if (item is not WcsFieldDefinition field) continue;

            if (field.Editor == WcsEditorKind.Boolean)
                fieldColumns.Add(BuildSwitchColumn(field, $"Entity.{field.Property}", true));
            else if (IsStatusField(field))
                fieldColumns.Add(BuildSwitchColumn(field, $"Entity.{field.Property}", 1));
            else
                fieldColumns.Add(BuildTextColumn(field));
        }

        // 一个字段列都没生成出来，说明字段定义或绑定出了问题。
        // 此时刻意不补复选列/操作列——否则表格「看起来有列」，自检的列数断言就失效了。
        if (fieldColumns.Count == 0) return;

        _grid.Columns.Clear();

        _grid.Columns.Add(BuildCheckColumn());

        foreach (var column in fieldColumns)
        {
            ApplyColumnStyles(column);
            _grid.Columns.Add(column);
        }

        var actionColumn = BuildActionColumn();
        if (actionColumn is not null)
        {
            ApplyColumnStyles(actionColumn);
            _grid.Columns.Add(actionColumn);
        }
    }

    /// <summary>
    /// 把单元格 / 表头样式挂到「列」上。
    /// <para>
    /// 为什么不放在 <c>WcsDataGridStyle</c> 里用 <c>DataGrid.CellStyle</c>：
    /// MaterialDesign 的 <c>MaterialDesign2.Defaults.xaml</c> 为 <c>DataGridCell</c> 与
    /// <c>DataGridColumnHeader</c> 定义了隐式样式，它会顶掉 DataGrid 上的 CellStyle /
    /// ColumnHeaderStyle（实测：单元格内边距变成 MaterialDesign 的 16,8，本意是 12,0），
    /// 但列级的 <c>DataGridColumn.CellStyle</c> / <c>HeaderStyle</c> 会直接赋成局部值，稳定生效。
    /// 复选列另有零内边距样式，见 <see cref="BuildCheckColumn"/>。
    /// </para>
    /// </summary>
    private void ApplyColumnStyles(DataGridColumn column)
    {
        if (column.CellStyle is null && TryFindStyle("WcsDataGridCellStyle") is { } cellStyle)
            column.CellStyle = cellStyle;

        if (column.HeaderStyle is null && TryFindStyle("WcsDataGridColumnHeaderStyle") is { } headerStyle)
            column.HeaderStyle = headerStyle;
    }

    /// <summary>「状态标签」型字段：库里存 0/1，界面上应显示为开关。</summary>
    private static bool IsStatusField(WcsFieldDefinition field)
        => field.Editor is WcsEditorKind.Integer
           && field.Property is "StockStatus" or "TaskStatus" or "HandleStatus"
              or "LoginStatus" or "OperStatus" or "SendStatus";

    // ---------------------------------------------------------------- 列构造

    private DataGridTextColumn BuildTextColumn(WcsFieldDefinition field)
    {
        var binding = new Binding($"Entity.{field.Property}")
        {
            Mode = BindingMode.OneWay,
        };

        if (!string.IsNullOrEmpty(field.Format))
            binding.StringFormat = field.Format;

        return new DataGridTextColumn
        {
            Header = BuildHeader(field.HeaderKey),
            Binding = binding,
            IsReadOnly = true,
            Width = ResolveWidth(field.Width, 140),
            MinWidth = 70,
        };
    }

    /// <summary>
    /// 蓝色圆点开关列（文档里的「启用 / 禁用」「在线 / 离线」都是这个形态）。
    /// <para>
    /// 刻意做成不可交互（样式里设了 IsHitTestVisible=False）：这一列没有确认步骤，
    /// 一次误点就是一次静默写库。需要改状态请走行内「修改」。
    /// </para>
    /// </summary>
    private DataGridTemplateColumn BuildSwitchColumn(WcsFieldDefinition field, string bindingPath, object onValue)
    {
        var checkBox = new FrameworkElementFactory(typeof(CheckBox));
        checkBox.SetValue(FrameworkElement.StyleProperty, TryFindStyle("WcsSwitchStyle"));
        checkBox.SetBinding(ToggleButton.IsCheckedProperty, new Binding(bindingPath)
        {
            Mode = BindingMode.OneWay,
            Converter = new ValueEqualsConverter(onValue),
        });

        return new DataGridTemplateColumn
        {
            Header = BuildHeader(field.HeaderKey),
            CellTemplate = new DataTemplate { VisualTree = checkBox },
            Width = ResolveWidth(field.Width, 88),
        };
    }

    /// <summary>
    /// 表格最左侧的复选列：表头是全选（三态），单元格绑行包装的 IsChecked。
    /// <para>
    /// 表头刻意用「活元素」而不是 <c>new DataTemplate { VisualTree = ... }</c>：
    /// <c>DataGridColumn.Header</c> 收到 <see cref="DataTemplate"/> 时并不会把它当模板展开，
    /// 而是当成普通内容交给 ContentPresenter，结果渲染成 <c>DataTemplate.ToString()</c>
    /// 即「System.Windows.DataTemplate」这串字符——被列宽裁掉后看起来就是表头里三个点。
    /// 单元格的 CellTemplate 不受此限，仍是模板。
    /// </para>
    /// </summary>
    private DataGridTemplateColumn BuildCheckColumn()
    {
        var cell = new FrameworkElementFactory(typeof(CheckBox));
        cell.SetValue(FrameworkElement.StyleProperty, TryFindStyle("WcsRowCheckBoxStyle"));
        cell.SetBinding(ToggleButton.IsCheckedProperty, new Binding("IsChecked")
        {
            Mode = BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
        });

        // 表头全选框：绑到走 VisualTree 上溯拿到的 DataGrid 的 DataContext（即页面 VM），
        // 表头元素不在行的可视树分支上，用行包装对象取不到 IsAllChecked。
        var header = new CheckBox
        {
            Style = TryFindStyle("WcsRowCheckBoxStyle"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        header.SetBinding(ToggleButton.IsCheckedProperty, new Binding("DataContext.IsAllChecked")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(DataGrid), 1),
            Mode = BindingMode.TwoWay,
        });

        return new DataGridTemplateColumn
        {
            Header = header,
            CellTemplate = new DataTemplate { VisualTree = cell },
            Width = new DataGridLength(CheckColumnWidth),
            MinWidth = CheckColumnWidth,
            CanUserResize = false,
            CanUserSort = false,
            CellStyle = TryFindStyle("WcsCheckCellStyle"),
            HeaderStyle = TryFindStyle("WcsCheckHeaderStyle"),
        };
    }

    /// <summary>
    /// 行内操作列。
    /// <para>
    /// 有增删改权限 → 「修改 / 删除」；只读页面（操作日志、登录日志等）→ 「详细」。
    /// 这正是文档里两类页面在操作列上的区别。
    /// </para>
    /// </summary>
    private DataGridTemplateColumn? BuildActionColumn()
    {
        var canEdit = ReadFlag("CanEditVisible");
        var canDelete = ReadFlag("CanDeleteVisible");

        var panel = new FrameworkElementFactory(typeof(StackPanel));
        panel.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        panel.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        var added = 0;

        if (canEdit)
        {
            panel.AppendChild(BuildLinkButton("WcsLinkButtonStyle", "Wcs.A.Edit", "EditRowCommand"));
            added++;
        }

        if (canDelete)
        {
            panel.AppendChild(BuildLinkButton("WcsLinkButtonDangerStyle", "Wcs.A.Delete", "DeleteRowCommand"));
            added++;
        }

        if (added == 0)
        {
            panel.AppendChild(BuildLinkButton("WcsLinkButtonStyle", "Wcs.A.Detail", "DetailRowCommand"));
            added++;
        }

        return new DataGridTemplateColumn
        {
            Header = BuildHeader("Wcs.A.Operate"),
            CellTemplate = new DataTemplate { VisualTree = panel },
            Width = new DataGridLength(ActionColumnWidth),
            MinWidth = 90,
            CanUserResize = false,
            CanUserSort = false,
        };
    }

    /// <summary>行内的一个文字操作链接，命令绑到 UserControl（即 VM）上的参数化命令。</summary>
    private FrameworkElementFactory BuildLinkButton(string styleKey, string headerKey, string commandName)
    {
        var button = new FrameworkElementFactory(typeof(Button));
        button.SetValue(FrameworkElement.StyleProperty, TryFindStyle(styleKey));
        button.SetValue(ContentControl.ContentProperty, ResolveText(headerKey));

        // 命令在 UserControl 的 DataContext（VM）上，而单元格的 DataContext 是行包装对象，
        // 所以必须显式上溯到 UserControl，并把当前行作为命令参数。
        button.SetBinding(ButtonBase.CommandProperty, new Binding($"DataContext.{commandName}")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(WcsCrudView), 1),
        });
        button.SetBinding(ButtonBase.CommandParameterProperty, new Binding());

        return button;
    }

    /// <summary>
    /// 构造列头。
    /// <para>
    /// 用 <see cref="TextBlock"/> 而不是直接给 <c>Header</c> 一个字符串：文档要求表头可换肤，
    /// TextBlock 能让主题的前景色（Gp.Brush.TextPrimary）通过 DataGridColumnHeader 的
    /// ContentPresenter 继承下去；直接给字符串则由 Header 内容的默认模板接管，颜色不受控。
    /// </para>
    /// </summary>
    private TextBlock BuildHeader(string resourceKey)
        => new() { Text = ResolveText(resourceKey) };

    // ---------------------------------------------------------------- 辅助

    private Style? TryFindStyle(string key) => TryFindResource(key) as Style;

    /// <summary>读 VM 上的可见性开关（CanEditVisible / CanDeleteVisible 等）。</summary>
    private bool ReadFlag(string propertyName)
    {
        if (DataContext is null) return false;

        try
        {
            return DataContext.GetType().GetProperty(propertyName)?.GetValue(DataContext) is true;
        }
        catch
        {
            return false;
        }
    }

    private string ResolveText(string resourceKey)
        => WcsLanguageResolver.Resolve(DataContext)?.GetString(resourceKey) ?? resourceKey;

    private static DataGridLength ResolveWidth(double width, double fallback)
        => width > 0
            ? new DataGridLength(width)
            : new DataGridLength(fallback);

    // ---------------------------------------------------------------- 事件

    /// <summary>「前往 N 页」输入框回车即跳页。</summary>
    private void OnGoToPageKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is null) return;

        var command = DataContext.GetType().GetProperty("GoToPageCommand")?.GetValue(DataContext) as ICommand;
        if (command?.CanExecute(null) == true) command.Execute(null);

        e.Handled = true;
    }

    /// <summary>工具栏「更多」：左键点击展开（ContextMenu 默认只响应右键）。</summary>
    private void OnMoreClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.ContextMenu is null) return;

        // ContextMenu 不在可视树上，DataContext 不会自动继承，必须显式塞进去，
        // 否则菜单项里的 EditCommand / DeleteCommand 全部绑不到。
        button.ContextMenu.PlacementTarget = button;
        button.ContextMenu.Placement = PlacementMode.Bottom;
        button.ContextMenu.DataContext = DataContext;
        button.ContextMenu.IsOpen = true;
    }
}

/// <summary>值相等 → true。用于把 0/1 状态字段映射成开关的勾选态。</summary>
internal sealed class ValueEqualsConverter : IValueConverter
{
    private readonly object _target;

    public ValueEqualsConverter(object target) => _target = target;

    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        => Equals(value, _target);

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        => throw new NotSupportedException();
}
