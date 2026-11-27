using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using WhTechGP.Application.Plugins;
using WhTechGP.Application.Services;

namespace WhTechGP.Application.ViewModels;

/// <summary>
/// 关于页 ViewModel：展示程序与插件信息。
/// </summary>
public partial class AboutViewModel : ObservableObject, IDisposable
{
    private readonly ILanguageService _languageService;
    private readonly IEnumerable<PluginDescriptor> _plugins;
    private bool _disposed;

    public AboutViewModel(ILanguageService languageService, IEnumerable<PluginDescriptor> plugins)
    {
        _languageService = languageService;
        _plugins = plugins;

        _languageService.LanguageChanged += OnLanguageChanged;
        RefreshPluginSummary();
    }

    public string AppName => _languageService.GetString("AppTitle");

    public string Version => Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "1.0.0";

    /// <summary>
    /// 版本号显示文本（如「版本 1.0.0」）。
    /// <para>
    /// 不能写成 XAML 里的 <c>StringFormat={lex:Loc ...}</c>：语言切换时 LocExtension
    /// 会尝试修改已生效 Binding 的 StringFormat，WPF 会抛「无法更改已经使用的绑定」。
    /// 因此格式化文案在这里按当前语言拼好，再整体绑定出去。
    /// </para>
    /// </summary>
    public string VersionText => string.Format(_languageService.GetString("About.VersionFormat"), Version);

    [ObservableProperty]
    private string _pluginSummary = "";

    private void RefreshPluginSummary()
    {
        var list = _plugins.Select(p => $"• {p.Name} ({p.Id}) v{p.Version}").ToList();
        PluginSummary = list.Count == 0
            ? _languageService.GetString("About.NoPlugins")
            : string.Join("\n", list);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(AppName));
        OnPropertyChanged(nameof(VersionText));
        RefreshPluginSummary();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _languageService.LanguageChanged -= OnLanguageChanged;
    }
}
