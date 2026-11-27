using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using WhTechGP.Application.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Application.Services;

/// <summary>
/// 导航服务：根据视图类型名解析类型、创建页面实例并交给宿主显示。
/// 支持从主程序集与插件程序集（独立加载上下文）中解析类型。
/// </summary>
public interface INavigationService
{
    /// <summary>当前内容宿主（兼容单内容区模式）。</summary>
    ContentControl? Host { get; set; }

    /// <summary>导航到指定页面类型。</summary>
    void Navigate(Type viewType);

    /// <summary>通过全名反射导航。</summary>
    bool Navigate(string wpfTypeName);

    /// <summary>按类型全名解析类型（含插件程序集）。</summary>
    Type? ResolveType(string wpfTypeName);

    /// <summary>
    /// 为视图自动匹配 ViewModel 类型（约定 XxxView → XxxViewModel）。
    /// 必须跨程序集查找：ViewModel 通常在应用层或插件的 ViewModels 命名空间，
    /// 只在视图自身程序集里找会导致匹配失败、DataContext 为空、页面上所有按钮失效。
    /// </summary>
    Type? ResolveViewModelType(Type viewType);

    /// <summary>为视图绑定 ViewModel（仅在尚未设置 DataContext 时自动匹配）。</summary>
    void BindViewModel(FrameworkElement element, Type viewType);

    /// <summary>创建指定类型的视图实例（优先 DI）。</summary>
    object? CreateView(string wpfTypeName);

    /// <summary>清空内容区。</summary>
    void Clear();
}

public class NavigationService : INavigationService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IPluginManager _pluginManager;

    public NavigationService(IServiceProvider serviceProvider, IPluginManager pluginManager)
    {
        _serviceProvider = serviceProvider;
        _pluginManager = pluginManager;
    }

    public ContentControl? Host { get; set; }

    public void Navigate(Type viewType)
    {
        if (Host is null) return;

        var instance = _serviceProvider.GetService(viewType)
                       ?? ActivatorUtilities.CreateInstance(_serviceProvider, viewType);

        if (instance is not FrameworkElement element)
            throw new InvalidOperationException($"类型 {viewType.FullName} 不是有效的 WPF 元素。");

        // 约定绑定：XxxView 自动挂 XxxViewModel。
        // 缺了这一步，页面能显示但所有 Command 绑定都落空——按钮点了没反应。
        BindViewModel(element, viewType);

        Host.Content = element;
    }

    /// <summary>为视图绑定 ViewModel（仅在尚未设置 DataContext 时自动匹配）。</summary>
    public void BindViewModel(FrameworkElement element, Type viewType)
    {
        if (element.DataContext is not null) return;

        var vmType = ResolveViewModelType(viewType);
        if (vmType is null) return;

        try
        {
            element.DataContext = _serviceProvider.GetService(vmType)
                                  ?? ActivatorUtilities.CreateInstance(_serviceProvider, vmType);
        }
        catch
        {
            // 绑定失败不应拖垮页面显示
        }
    }

    public bool Navigate(string wpfTypeName)
    {
        var type = ResolveType(wpfTypeName);
        if (type is null) return false;

        Navigate(type);
        return true;
    }

    public Type? ResolveType(string wpfTypeName)
    {
        if (string.IsNullOrWhiteSpace(wpfTypeName)) return null;

        foreach (var assembly in EnumerateAssemblies())
        {
            Type? type;
            try
            {
                type = assembly.GetType(wpfTypeName, throwOnError: false, ignoreCase: false);
            }
            catch
            {
                // 忽略单个程序集的类型解析异常
                continue;
            }

            if (type is not null) return type;
        }

        return null;
    }

    public Type? ResolveViewModelType(Type viewType)
    {
        var fullName = viewType.FullName;
        if (string.IsNullOrEmpty(fullName)) return null;

        var simple = fullName.EndsWith("View", StringComparison.Ordinal)
            ? fullName[..^4] + "ViewModel"
            : fullName + "ViewModel";

        // 候选一：同命名空间（WhTechGP.xxx.Views.XxxView → WhTechGP.xxx.Views.XxxViewModel）
        // 候选二：宿主约定（WhTechGP.Presentation.Views.* → WhTechGP.Application.ViewModels.*）
        // 候选三：命名空间替换（*.Views.* → *.ViewModels.*）
        var candidates = new List<string> { simple };

        const string presentationViews = "WhTechGP.Presentation.Views.";
        if (simple.StartsWith(presentationViews, StringComparison.Ordinal))
            candidates.Add("WhTechGP.Application.ViewModels." + simple[presentationViews.Length..]);

        var viewsIndex = simple.LastIndexOf(".Views.", StringComparison.Ordinal);
        if (viewsIndex >= 0)
            candidates.Add(simple[..viewsIndex] + ".ViewModels." + simple[(viewsIndex + ".Views.".Length)..]);

        foreach (var candidate in candidates)
        {
            var type = ResolveType(candidate);
            if (type is not null) return type;
        }

        // 兜底：按类型名在所有程序集（含插件 ALC）中查找同名 ViewModel
        var targetName = simple[(simple.LastIndexOf('.') + 1)..];

        foreach (var assembly in EnumerateAssemblies())
        {
            try
            {
                var match = assembly.GetTypes()
                    .FirstOrDefault(t => t.Name == targetName && t.IsClass && !t.IsAbstract);

                if (match is not null) return match;
            }
            catch
            {
                // 忽略无法枚举类型的程序集
            }
        }

        return null;
    }

    /// <summary>默认加载上下文的程序集 + 插件独立加载上下文中的程序集。</summary>
    private IEnumerable<Assembly> EnumerateAssemblies()
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            yield return assembly;

        foreach (var plugin in _pluginManager.Plugins)
        {
            if (plugin.Assembly is not null)
                yield return plugin.Assembly;
        }
    }

    public object? CreateView(string wpfTypeName)
    {
        var type = ResolveType(wpfTypeName);
        if (type is null) return null;

        try
        {
            var instance = _serviceProvider.GetService(type)
                           ?? ActivatorUtilities.CreateInstance(_serviceProvider, type);

            if (instance is FrameworkElement element)
                BindViewModel(element, type);

            return instance;
        }
        catch
        {
            return null;
        }
    }

    public void Clear()
    {
        if (Host is not null) Host.Content = null;
    }
}
