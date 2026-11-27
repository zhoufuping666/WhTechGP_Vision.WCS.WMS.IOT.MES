using System.IO;
using System.Reflection;
using System.Runtime.Loader;

namespace WhTechGP.Application.Plugins;

/// <summary>
/// 插件程序集加载上下文（融合 WhTech的 DllLoader 思想并升级为可卸载的 ALC）。
/// <para>
/// 策略：<br/>
/// 1）宿主已提供的程序集（WhTechGP.*、框架与三方库）与宿主共享，避免类型不兼容；<br/>
/// 2）插件私有依赖由 <see cref="AssemblyDependencyResolver"/> 依据插件的 deps.json 解析；<br/>
/// 3）上下文可收集（collectible），为插件卸载与热更新留出能力。
/// </para>
/// </summary>
public class PluginLoadContext : AssemblyLoadContext
{
    /// <summary>始终与宿主共享的程序集前缀。</summary>
    private static readonly string[] SharedPrefixes =
    {
        "WhTechGP.",
        "System.",
        "Microsoft.",
        "WindowsBase",
        "PresentationCore",
        "PresentationFramework",
        "WindowsFormsIntegration",
        "ReachFramework",
        "netstandard",
        "mscorlib",
        "MaterialDesign",
        "CommunityToolkit",
        "WPFLocalizeExtension",
        "AvalonDock",
        "MahApps",
        "ControlzEx",
        "Dapper",
        "MySql.",
        "Xceed",
    };

    /// <summary>
    /// 「插件侧共享库」的例外清单：名字以 WhTechGP. 开头，但宿主并不引用它们。
    /// <para>
    /// 这些库由插件之间彼此引用，物理位置就在插件的 Plugins 输出目录里。若也按
    /// <see cref="SharedPrefixes"/> 交回默认上下文，默认上下文里根本没加载过它，
    /// 插件会直接抛 FileNotFoundException 变成 Faulted —— 现场表现是
    /// 「插件装上了但一启动就报错」。
    /// </para>
    /// <para>
    /// 历史：清单里原本是 <c>WhTechGP.Plugins.Wcs.Common</c>（WCS 的框架基类库）。
    /// WCS 的 9 个工程合并为单个 <c>WhTechGP.Plugins.Wcs</c> 后，它本身就是一个含 XAML 的
    /// UI 插件、由 <see cref="PluginManager"/> 直接加载进默认上下文，不再需要走这条路。
    /// 机制保留，供日后出现新的插件间共享库时使用。
    /// </para>
    /// </summary>
    private static readonly string[] PluginSharedAssemblies =
    {
    };

    private readonly AssemblyDependencyResolver _resolver;

    /// <summary>插件所在目录：插件间互相引用的共享库要从这里解析。</summary>
    private readonly string _pluginDirectory;

    public PluginLoadContext(string pluginPath, bool isCollectible = true)
        : base(Path.GetFileNameWithoutExtension(pluginPath), isCollectible)
    {
        _resolver = new AssemblyDependencyResolver(pluginPath);
        _pluginDirectory = Path.GetDirectoryName(pluginPath) ?? string.Empty;
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        var name = assemblyName.Name;
        if (string.IsNullOrEmpty(name)) return null;

        // 0）插件侧共享库（WhTechGP.Plugins.Wcs.* 之类的横向库）：不走宿主共享，
        //    直接从插件目录按文件名加载，同一个库在所有插件上下文里复用同一份实例。
        if (IsPluginSharedAssembly(name))
            return LoadPluginSharedAssembly(name);

        // 1）宿主共享程序集：交回默认上下文，保证类型统一
        if (SharedPrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            return null;

        // 2）已由默认上下文加载的类型优先复用
        try
        {
            var loaded = Default.LoadFromAssemblyName(assemblyName);
            if (loaded is not null) return loaded;
        }
        catch
        {
            // 默认上下文没有该程序集，继续走插件私有解析
        }

        // 3）插件私有依赖
        var path = _resolver.ResolveAssemblyToPath(assemblyName);
        return path is null ? null : LoadFromAssemblyPath(path);
    }

    private static bool IsPluginSharedAssembly(string name)
        => PluginSharedAssemblies.Any(p => string.Equals(name, p, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// 加载插件之间共享的库，带同目录回退。
    /// <para>
    /// 顺序：先用宿主默认上下文已加载的那一份（保证不重复加载出两套类型），
    /// 再走 deps.json，最后按「插件目录 / 库名.dll」直接加载。
    /// </para>
    /// </summary>
    private Assembly? LoadPluginSharedAssembly(string name)
    {
        foreach (var context in All)
        {
            var existing = context.Assemblies.FirstOrDefault(
                a => string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase));

            if (existing is not null) return existing;
        }

        var fromDeps = _resolver.ResolveAssemblyToPath(new AssemblyName(name));
        if (fromDeps is not null && File.Exists(fromDeps))
            return LoadFromAssemblyPath(fromDeps);

        var local = Path.Combine(_pluginDirectory, name + ".dll");
        return File.Exists(local) ? LoadFromAssemblyPath(local) : null;
    }

    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
    {
        var path = _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
        return path is null ? IntPtr.Zero : LoadUnmanagedDllFromPath(path);
    }
}
