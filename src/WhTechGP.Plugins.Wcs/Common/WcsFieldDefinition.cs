namespace WhTechGP.Plugins.Wcs.Common;

/// <summary>
/// 字段编辑器类型。决定新增/编辑弹窗里该字段用哪种输入控件，以及值如何转换。
/// </summary>
public enum WcsEditorKind
{
    /// <summary>单行文本。</summary>
    Text = 0,

    /// <summary>多行文本（备注、报文等）。</summary>
    Multiline = 1,

    /// <summary>整数。</summary>
    Integer = 2,

    /// <summary>小数。</summary>
    Decimal = 3,

    /// <summary>布尔复选框。</summary>
    Boolean = 4,

    /// <summary>下拉列表（取值来自 <see cref="WcsFieldDefinition.Options"/>）。</summary>
    Combo = 5,

    /// <summary>下拉列表，但取值来自另一个业务表的字典（<see cref="WcsFieldDefinition.LookupKind"/>）。</summary>
    Lookup = 6,

    /// <summary>只读展示（如系统生成的编码）。</summary>
    ReadOnly = 7,
}

/// <summary>下拉候选来源。用于 <see cref="WcsEditorKind.Lookup"/>。</summary>
public enum WcsLookupKind
{
    None = 0,
    Warehouse,
    Zone,
    Aisle,
    Location,
    Station,
    PalletType,
    MaterialType,
    Device,
    ExecutorGroup,
    CarModel,
    Car,
    DictType,
}

/// <summary>下拉候选（编码 + 显示名）。</summary>
public sealed class WcsOption
{
    public WcsOption()
    {
    }

    public WcsOption(string value, string text)
    {
        Value = value;
        Text = text;
    }

    /// <summary>回写到实体属性的值。</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>界面显示文本。</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>值的本地化资源键（有则优先取翻译，取不到用 <see cref="Text"/>）。</summary>
    public string? TextKey { get; set; }

    public override string ToString() => Text;
}

/// <summary>
/// 一个业务字段的完整描述：既驱动 DataGrid 列，也驱动编辑弹窗的输入控件。
/// <para>
/// 为什么要有这个东西：WCS 有 39 个页面、平均每页 8~12 个字段，合计 400 多个字段。
/// 若每个页面都手写一遍「DataGrid 列 + 弹窗表单 + 保存时类型转换」，
/// 代码量会翻好几倍，而且「改一个字段名忘了改另一处」这种问题几乎必然发生。
/// 把字段集中声明一次，列与表单都由它生成，是一致性的唯一可靠保证。
/// </para>
/// </summary>
public sealed class WcsFieldDefinition
{
    public WcsFieldDefinition()
    {
    }

    public WcsFieldDefinition(string property, string headerKey, WcsEditorKind editor = WcsEditorKind.Text)
    {
        Property = property;
        HeaderKey = headerKey;
        Editor = editor;
    }

    /// <summary>实体属性名（反射读写用）。</summary>
    public string Property { get; set; } = string.Empty;

    /// <summary>表头 / 标签的资源键（如 <c>Wcs.F.Code</c>）。</summary>
    public string HeaderKey { get; set; } = string.Empty;

    /// <summary>界面控件类型。</summary>
    public WcsEditorKind Editor { get; set; } = WcsEditorKind.Text;

    /// <summary>下拉候选来源（<see cref="WcsEditorKind.Lookup"/> 时有效）。</summary>
    public WcsLookupKind LookupKind { get; set; } = WcsLookupKind.None;

    /// <summary>固定下拉候选（<see cref="WcsEditorKind.Combo"/> 时有效）。</summary>
    public List<WcsOption> Options { get; set; } = new();

    /// <summary>列宽（像素；0 表示自适应填充剩余宽度）。</summary>
    public double Width { get; set; } = 140;

    /// <summary>是否可空。可空字段在保存时把空串写回 <c>null</c>。</summary>
    public bool IsNullable { get; set; } = true;

    /// <summary>是否只读（新增/编辑弹窗中禁用）。</summary>
    public bool IsReadOnly { get; set; }

    /// <summary>是否参与搜索（关键字模糊匹配这些字段）。</summary>
    public bool IsSearchable { get; set; } = true;

    /// <summary>是否在表格中显示。</summary>
    public bool ShowInGrid { get; set; } = true;

    /// <summary>是否在编辑弹窗中显示。</summary>
    public bool ShowInEditor { get; set; } = true;

    /// <summary>是否必填（保存前校验）。</summary>
    public bool IsRequired { get; set; }

    /// <summary>格式化字符串（日期 <c>yyyy-MM-dd HH:mm</c>、小数 <c>0.##</c>）。</summary>
    public string? Format { get; set; }

    /// <summary>编辑弹窗中占用的列数（1 或 2，默认 1）。</summary>
    public int ColumnSpan { get; set; } = 1;

    /// <summary>列只读（不显示编辑弹窗）。</summary>
    public static WcsFieldDefinition ReadOnlyColumn(string property, string headerKey, double width = 140)
        => new(property, headerKey, WcsEditorKind.ReadOnly) { Width = width, ShowInEditor = false, IsSearchable = false };
}

/// <summary>
/// 字段定义的流式构造器。让 39 个页面的字段声明保持短小、可读。
/// </summary>
public static class WcsFieldExtensions
{
    public static WcsFieldDefinition WithWidth(this WcsFieldDefinition field, double width)
    {
        field.Width = width;
        return field;
    }

    public static WcsFieldDefinition Required(this WcsFieldDefinition field)
    {
        field.IsRequired = true;
        field.IsNullable = false;
        return field;
    }

    public static WcsFieldDefinition HideInGrid(this WcsFieldDefinition field)
    {
        field.ShowInGrid = false;
        return field;
    }

    public static WcsFieldDefinition HideInEditor(this WcsFieldDefinition field)
    {
        field.ShowInEditor = false;
        return field;
    }

    public static WcsFieldDefinition ReadOnlyField(this WcsFieldDefinition field)
    {
        field.IsReadOnly = true;
        return field;
    }

    /// <summary>把字段标记为长文本（编辑弹窗里占满整行）。</summary>
    public static WcsFieldDefinition Wide(this WcsFieldDefinition field)
    {
        field.ColumnSpan = 2;
        field.Width = 260;
        return field;
    }

    public static WcsFieldDefinition Format(this WcsFieldDefinition field, string format)
    {
        field.Format = format;
        return field;
    }

    /// <summary>追加固定下拉候选。</summary>
    public static WcsFieldDefinition WithOption(this WcsFieldDefinition field, string value, string text, string? textKey = null)
    {
        field.Options.Add(new WcsOption(value, text) { TextKey = textKey });
        return field;
    }

    /// <summary>把候选批量加入（value = text 的简单场景）。</summary>
    public static WcsFieldDefinition WithOptions(this WcsFieldDefinition field, params string[] values)
    {
        foreach (var v in values) field.Options.Add(new WcsOption(v, v));
        return field;
    }

    /// <summary>候选来自另一个业务表。</summary>
    public static WcsFieldDefinition FromLookup(this WcsFieldDefinition field, WcsLookupKind kind)
    {
        field.Editor = WcsEditorKind.Lookup;
        field.LookupKind = kind;
        return field;
    }
}
