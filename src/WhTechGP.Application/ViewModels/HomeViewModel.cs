using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WhTechGP.Application.Models;
using WhTechGP.Application.Services;

namespace WhTechGP.Application.ViewModels;

/// <summary>
/// 首页 ViewModel：展示平台概览卡片。
/// <para>
/// 卡片文案走本地化资源键，并订阅语言变更事件实时重建——
/// 否则切换语言后首页仍停留在旧语言。
/// </para>
/// </summary>
public partial class HomeViewModel : ObservableObject, IDisposable
{
    private static readonly (string TitleKey, string DescKey, string Icon)[] Cards =
    {
        ("Home.Feature1.Title", "Home.Feature1.Desc", "Puzzle"),
        ("Home.Feature2.Title", "Home.Feature2.Desc", "ShieldKey"),
        ("Home.Feature3.Title", "Home.Feature3.Desc", "Palette"),
        ("Home.Feature4.Title", "Home.Feature4.Desc", "Translate"),
        ("Home.Feature5.Title", "Home.Feature5.Desc", "Database"),
        ("Home.Feature6.Title", "Home.Feature6.Desc", "Layers"),
    };

    private readonly ILanguageService _languageService;
    private bool _disposed;

    public ObservableCollection<StatCard> StatCards { get; } = new();

    public HomeViewModel(ILanguageService languageService)
    {
        _languageService = languageService;
        _languageService.LanguageChanged += OnLanguageChanged;
        BuildCards();
    }

    private void BuildCards()
    {
        StatCards.Clear();

        foreach (var (titleKey, descKey, icon) in Cards)
        {
            StatCards.Add(new StatCard
            {
                Title = _languageService.GetString(titleKey),
                Description = _languageService.GetString(descKey),
                Icon = icon,
            });
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => BuildCards();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _languageService.LanguageChanged -= OnLanguageChanged;
    }
}

public class StatCard
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Icon { get; set; } = "Star";
}
