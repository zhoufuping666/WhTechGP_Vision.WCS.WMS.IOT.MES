using WhTechGP.Application.Services;

namespace WhTechGP.Plugins.Wcs.Common;

/// <summary>
/// 由「需要感知语言变化」的 ViewModel 实现。
/// <para>
/// 用途：运行时动态生成的界面元素（如 <c>WcsCrudView</c> 按字段定义生成的 DataGrid 列头）
/// 没法在 XAML 里写 <c>lex:Loc</c>，只能自己去订阅语言事件刷新文本。
/// 通过这个接口把语言服务暴露出来，避免 View 直接去反射 ViewModel 的私有字段。
/// </para>
/// </summary>
public interface IWcsLanguageAware
{
    /// <summary>当前语言服务（可能为 null，调用方需容错）。</summary>
    ILanguageService? LanguageService { get; }

    /// <summary>取本地化文本（找不到时返回资源键本身）。</summary>
    string Localize(string key);
}

/// <summary>
/// 供 View 使用的语言服务解析辅助：优先从 DataContext 取，取不到再从主窗口兜底。
/// </summary>
public static class WcsLanguageResolver
{
    /// <summary>从任意对象（通常是 View 的 DataContext）解析语言服务。</summary>
    public static ILanguageService? Resolve(object? dataContext)
    {
        if (dataContext is IWcsLanguageAware aware) return aware.LanguageService;

        // 兜底：主窗口的 DataContext（宿主 MainViewModel）持有语言服务
        var main = System.Windows.Application.Current?.MainWindow;
        return main?.DataContext is IWcsLanguageAware fallback ? fallback.LanguageService : null;
    }
}
