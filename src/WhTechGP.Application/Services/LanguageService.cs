using System.Globalization;
using System.Resources;
using WhTechGP.Application.Models;
using WPFLocalizeExtension.Engine;

namespace WhTechGP.Application.Services;

/// <summary>
/// 本地化资源提供器。宿主注册自己的 resx；插件也可实现此接口注册自己的资源，
/// 从而实现「插件自带语言包、随主程序一键切换」。
/// </summary>
public interface IResourceProvider
{
    /// <summary>按文化查找资源字符串，找不到返回 null（不抛异常）。</summary>
    string? GetString(string key, CultureInfo culture);
}

/// <summary>
/// 基于标准 resx 生成代码的资源提供器基类。
/// </summary>
public abstract class ResxResourceProvider : IResourceProvider
{
    protected abstract ResourceManager ResourceManager { get; }

    public virtual string? GetString(string key, CultureInfo culture)
    {
        try
        {
            return ResourceManager.GetString(key, culture);
        }
        catch (MissingManifestResourceException)
        {
            return null;
        }
    }
}

/// <summary>
/// 多语言服务：一键切换界面语言 + 代码内取词。
/// <para>
/// 相比原先仅「切换 Culture」，补充了四件工程上必须的事：
/// 1) 语言选择持久化到本地偏好，重启后保持；
/// 2) 语言集合可运行时注册，插件可贡献语言包；
/// 3) 切换后广播 <see cref="LanguageChanged"/>，让菜单树、图表标题等非绑定文本跟着刷新；
/// 4) 提供 <see cref="GetString"/> 供 ViewModel 取词（ViewModel 里没法写 {lex:Loc}）。
/// </para>
/// </summary>
public interface ILanguageService
{
    IReadOnlyList<LanguageDefinition> SupportedLanguages { get; }

    LanguageDefinition CurrentLanguage { get; }

    /// <summary>语言切换完成（UI 可据此刷新非绑定文本）。</summary>
    event EventHandler? LanguageChanged;

    /// <summary>切换语言并持久化。</summary>
    void SetLanguage(string code);

    /// <summary>注册一门语言（插件可用）。</summary>
    void RegisterLanguage(LanguageDefinition language);

    /// <summary>从偏好恢复上次语言；未配置时按系统 UI 语言自动匹配。</summary>
    void Restore();

    /// <summary>取本地化文本；找不到时尝试默认语言，仍找不到返回 key 本身。</summary>
    string GetString(string key);

    /// <summary>尝试取本地化文本，找不到返回 null。</summary>
    string? GetStringOrNull(string key);

    /// <summary>当前是否为从右向左语言（阿拉伯语/希伯来语等，布局需要镜像）。</summary>
    bool IsRightToLeft { get; }
}

public class LanguageService : ILanguageService
{
    private readonly IPreferenceService _preferences;
    private readonly IEnumerable<IResourceProvider> _providers;
    private readonly List<LanguageDefinition> _languages;
    private LanguageDefinition _currentLanguage;

    public LanguageService(IPreferenceService preferences, IEnumerable<IResourceProvider>? providers = null)
    {
        _preferences = preferences;
        _providers = providers ?? Enumerable.Empty<IResourceProvider>();
        _languages = CreateBuiltInLanguages();
        _currentLanguage = _languages[0];
    }

    public IReadOnlyList<LanguageDefinition> SupportedLanguages => _languages;

    public LanguageDefinition CurrentLanguage => _currentLanguage;

    public bool IsRightToLeft => _currentLanguage.IsRightToLeft;

    public event EventHandler? LanguageChanged;

    private static List<LanguageDefinition> CreateBuiltInLanguages() => new()
    {
        new LanguageDefinition { Code = "zh-CN", DisplayName = "简体中文", NativeName = "简体中文", Flag = "🇨🇳" },
        new LanguageDefinition { Code = "zh-TW", DisplayName = "繁體中文", NativeName = "繁體中文", Flag = "🇨🇳" },
        new LanguageDefinition { Code = "en-US", DisplayName = "English", NativeName = "English", Flag = "🇺🇸" },
        new LanguageDefinition { Code = "ja-JP", DisplayName = "日本語", NativeName = "日本語", Flag = "🇯🇵" },
        new LanguageDefinition { Code = "ko-KR", DisplayName = "한국어", NativeName = "한국어", Flag = "🇰🇷" },
        new LanguageDefinition { Code = "de-DE", DisplayName = "Deutsch", NativeName = "Deutsch", Flag = "🇩🇪" },
        new LanguageDefinition { Code = "ru-RU", DisplayName = "Русский", NativeName = "Русский", Flag = "🇷🇺" },
    };

    public void RegisterLanguage(LanguageDefinition language)
    {
        if (language is null || string.IsNullOrWhiteSpace(language.Code)) return;

        var index = _languages.FindIndex(l => string.Equals(l.Code, language.Code, StringComparison.OrdinalIgnoreCase));
        if (index >= 0) _languages[index] = language;
        else _languages.Add(language);
    }

    public void SetLanguage(string code)
    {
        var lang = _languages.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase))
                   ?? _languages[0];

        if (ReferenceEquals(lang, _currentLanguage) && CultureInfo.CurrentUICulture.Name == lang.Code)
            return;

        _currentLanguage = lang;
        _preferences.Set(PreferenceKeys.Language, lang.Code);

        var culture = SafeCulture(lang.Code);

        // WPFLocalizeExtension 全局 Culture：触发所有 {lex:Loc} 绑定重算
        LocalizeDictionary.Instance.Culture = culture;

        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;

        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Restore()
    {
        var saved = _preferences.GetString(PreferenceKeys.Language);
        if (string.IsNullOrWhiteSpace(saved))
        {
            // 未配置：按系统 UI 语言匹配，匹配不上退回中文
            var sys = CultureInfo.CurrentUICulture.Name;
            saved = _languages.Any(l => l.Code.Equals(sys, StringComparison.OrdinalIgnoreCase))
                ? sys
                : _languages.Any(l => l.Code[..2].Equals(sys[..2], StringComparison.OrdinalIgnoreCase))
                    ? _languages.First(l => l.Code[..2].Equals(sys[..2], StringComparison.OrdinalIgnoreCase)).Code
                    : "zh-CN";
        }

        SetLanguage(saved);
    }

    public string GetString(string key)
        => GetStringOrNull(key) ?? key;

    public string? GetStringOrNull(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;

        var culture = SafeCulture(_currentLanguage.Code);

        foreach (var provider in _providers)
        {
            var value = provider.GetString(key, culture);
            if (!string.IsNullOrEmpty(value)) return value;
        }

        // 回退到默认语言，避免新增语言包未覆盖全部词条时界面出现空白
        var fallback = SafeCulture("en-US");
        if (!Equals(fallback, culture))
        {
            foreach (var provider in _providers)
            {
                var value = provider.GetString(key, fallback);
                if (!string.IsNullOrEmpty(value)) return value;
            }
        }

        return null;
    }

    private static CultureInfo SafeCulture(string code)
    {
        try
        {
            return new CultureInfo(code);
        }
        catch (CultureNotFoundException)
        {
            return new CultureInfo("zh-CN");
        }
    }
}
