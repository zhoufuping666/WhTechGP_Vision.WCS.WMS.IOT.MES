using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;

namespace WhTechGP.Plugins.Wcs.Common;

/// <summary>详情弹窗 ViewModel 的非泛型基类（窗口不可能是泛型的）。</summary>
public abstract class WcsDetailViewModelBase : ObservableObject
{
    public abstract string Title { get; }

    public abstract ObservableCollection<WcsDetailItem> Items { get; }

    public abstract event EventHandler? RequestClose;
}

/// <summary>只读详情弹窗的 ViewModel（日志类页面「详细」按钮）。</summary>
public partial class WcsDetailViewModel<T> : WcsDetailViewModelBase where T : class
{
    private readonly ILanguageService? _languageService;

    public WcsDetailViewModel(
        T entity,
        IReadOnlyList<WcsFieldDefinition> fields,
        string title,
        ILanguageService? languageService = null)
    {
        _languageService = languageService;
        Title = title;

        foreach (var field in fields.Where(f => f.ShowInEditor))
        {
            var value = WcsReflection.GetText(entity, field.Property);
            if (value.Length == 0) continue;

            Items.Add(new WcsDetailItem(
                _languageService?.GetString(field.HeaderKey) ?? field.HeaderKey,
                value,
                field.Editor is WcsEditorKind.Multiline));
        }
    }

    public override string Title { get; }

    public override ObservableCollection<WcsDetailItem> Items { get; } = new();

    [RelayCommand]
    private void Close() => RequestClose?.Invoke(this, EventArgs.Empty);

    public override event EventHandler? RequestClose;
}

/// <summary>详情里的一行（标签 + 值）。</summary>
public sealed class WcsDetailItem
{
    public WcsDetailItem(string label, string value, bool isLongText = false)
    {
        Label = label;
        Value = value;
        IsLongText = isLongText;
    }

    public string Label { get; }

    public string Value { get; }

    /// <summary>长文本（报文、SQL）用等宽字体铺满整行显示。</summary>
    public bool IsLongText { get; }
}
