using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;

namespace WhTechGP.Plugins.Wcs.Common;

/// <summary>
/// 编辑弹窗 ViewModel 的非泛型基类。
/// <para>
/// 存在的意义：<see cref="Views.WcsEditWindow"/> 要照顾所有实体类型，
/// 不可能声明成泛型窗口（XAML 不支持泛型 x:Class）。窗口只依赖这个基类暴露的成员。
/// </para>
/// </summary>
public abstract class WcsEditViewModelBase : ObservableObject
{
    /// <summary>表单字段行。</summary>
    public abstract ObservableCollection<WcsEditFieldItem> Items { get; }

    /// <summary>初始化表单（读取实体值 + 加载下拉候选）。</summary>
    public abstract Task InitializeAsync();

    /// <summary>保存是否成功。</summary>
    public abstract bool Success { get; protected set; }

    /// <summary>请求关闭窗口。</summary>
    public abstract event EventHandler? RequestClose;
}

/// <summary>
/// 通用新增/编辑弹窗的 ViewModel。
/// <para>
/// 表单值统一以「字段名 → 文本」的字典承载，保存时再按实体属性的真实类型写回。
/// 这样 39 个页面共用同一个弹窗，新增一种控件类型只需改这里一处。
/// </para>
/// </summary>
public partial class WcsEditViewModel<T> : WcsEditViewModelBase where T : class
{
    private readonly T _entity;
    private readonly ILanguageService? _languageService;
    private readonly IWcsLookupService? _lookups;

    /// <summary>保存前校验钩子（由调用方注入，返回错误文案或 null）。</summary>
    public Func<T, string?>? Validate { get; set; }

    public WcsEditViewModel(
        T entity,
        bool isNew,
        IReadOnlyList<WcsFieldDefinition> fields,
        ILanguageService? languageService = null,
        IWcsLookupService? lookups = null)
    {
        _entity = entity;
        _languageService = languageService;
        _lookups = lookups;
        IsNew = isNew;

        Fields = fields.Where(f => f.ShowInEditor && f.Editor != WcsEditorKind.ReadOnly).ToList();

        foreach (var field in Fields)
            Items.Add(new WcsEditFieldItem(field, _languageService?.GetString(field.HeaderKey) ?? field.HeaderKey));
    }

    public bool IsNew { get; }

    public IReadOnlyList<WcsFieldDefinition> Fields { get; }

    /// <summary>表单字段行（含已本地化的标签）。</summary>
    public override ObservableCollection<WcsEditFieldItem> Items { get; } = new();

    /// <summary>下拉候选按键缓存（字段名 → 候选）。</summary>
    public Dictionary<string, ObservableCollection<WcsOption>> OptionSets { get; } = new();

    public string Title => IsNew
        ? string.Format(L(WcsKeys.Message.AddTitleFormat), L(TitleNameKey))
        : string.Format(L(WcsKeys.Message.EditTitleFormat), L(TitleNameKey));

    /// <summary>弹窗标题里的业务名（默认取第一个字段的名称；子类可覆写）。</summary>
    protected virtual string TitleNameKey => Fields.FirstOrDefault()?.HeaderKey ?? WcsKeys.Field.Name;

    [ObservableProperty] private string _errorMessage = string.Empty;

    public override event EventHandler? RequestClose;

    public override bool Success { get; protected set; }

    /// <summary>初始化：把实体值读进表单，并加载下拉候选。</summary>
    [RelayCommand]
    public override async Task InitializeAsync()
    {
        foreach (var item in Items)
        {
            item.Text = WcsReflection.GetText(_entity, item.Field.Property);
            item.BoolValue = IsTruthy(item.Text);
        }

        await LoadOptionsAsync();
    }

    private async Task LoadOptionsAsync()
    {
        foreach (var item in Items)
        {
            var options = new ObservableCollection<WcsOption>();

            if (item.Field.Editor == WcsEditorKind.Combo)
            {
                foreach (var option in item.Field.Options)
                {
                    // 候选文案优先走资源键，这样「自动 / 手动」能跟随语言切换
                    options.Add(option.TextKey is { Length: > 0 } key
                        ? new WcsOption(option.Value, _languageService?.GetString(key) ?? option.Text)
                        : option);
                }
            }
            else if (item.Field.Editor == WcsEditorKind.Lookup && _lookups is not null)
            {
                var loaded = await _lookups.GetOptionsAsync(item.Field.LookupKind);
                foreach (var option in loaded) options.Add(option);
            }

            OptionSets[item.Field.Property] = options;
            item.Options = options;
        }
    }

    [RelayCommand]
    private void Confirm()
    {
        // 必填校验
        foreach (var item in Items.Where(i => i.Field.IsRequired))
        {
            if (string.IsNullOrWhiteSpace(item.Text))
            {
                ErrorMessage = string.Format(L(WcsKeys.Message.RequiredMissing), item.Label);
                return;
            }
        }

        // 写回实体
        foreach (var item in Items)
        {
            var value = item.Field.Editor == WcsEditorKind.Boolean
                ? (item.BoolValue ? "True" : "False")
                : item.Text;

            WcsReflection.Set(_entity, item.Field.Property, value);
        }

        if (Validate?.Invoke(_entity) is { Length: > 0 } error)
        {
            ErrorMessage = error;
            return;
        }

        Success = true;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel()
    {
        Success = false;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }
    private static bool IsTruthy(string? text)
    {
        var normalized = text?.Trim().ToLowerInvariant();
        return normalized is "true" or "1" or "yes" or "y" or "是";
    }

    private string L(string key) => _languageService?.GetString(key) ?? key;
}

/// <summary>表单里的一个字段行。</summary>
public partial class WcsEditFieldItem : ObservableObject
{
    public WcsEditFieldItem(WcsFieldDefinition field, string label)
    {
        Field = field;
        Label = label;
    }

    public WcsFieldDefinition Field { get; }

    public string Label { get; }

    [ObservableProperty] private string _text = string.Empty;

    [ObservableProperty] private bool _boolValue;

    [ObservableProperty] private ObservableCollection<WcsOption> _options = new();

    /// <summary>下拉选中项（双向绑定到 ComboBox.SelectedItem）。</summary>
    [ObservableProperty] private WcsOption? _selectedOption;

    partial void OnSelectedOptionChanged(WcsOption? value)
    {
        if (value is not null) Text = value.Value;
    }

    partial void OnTextChanged(string value)
    {
        // 文本被外部（如初始化）设置时，同步下拉选中项，避免「文本对了但下拉显示空」
        if (Options.Count == 0) return;

        var match = Options.FirstOrDefault(o => string.Equals(o.Value, value, StringComparison.Ordinal));
        if (match is not null && !ReferenceEquals(match, SelectedOption))
            SelectedOption = match;
    }

    /// <summary>XAML 用：数值输入框绑定用。</summary>
    public bool IsNumeric => Field.Editor is WcsEditorKind.Integer or WcsEditorKind.Decimal;
}
