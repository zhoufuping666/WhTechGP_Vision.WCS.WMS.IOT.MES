using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace WhTechGP.Application.Plugins;

/// <summary>
/// 插件管理器：扫描插件目录、隔离加载程序集、注册服务、驱动插件生命周期。
/// <para>
/// 融合 WhTech的插件加载方法（目录扫描 + 特性声明 + 配置清单 + 逐个容错），
/// 并升级为：可卸载的 <see cref="PluginLoadContext"/> 隔离加载、JSON 插件清单、
/// 依赖排序、生命周期、运行时启用/禁用与诊断信息。
/// </para>
/// </summary>
public interface IPluginManager
{
    /// <summary>已发现的插件（含失败与禁用项）。</summary>
    IReadOnlyList<PluginDescriptor> Plugins { get; }

    /// <summary>插件目录。</summary>
    string PluginDirectory { get; }

    /// <summary>是否存在需要重启才能生效的变更（例如新插件或重新启用插件）。</summary>
    bool RestartRequired { get; }

    /// <summary>需要重启才能生效的插件名称列表。</summary>
    IReadOnlyList<string> PendingRestartPlugins { get; }

    /// <summary>插件状态变化（加载/失败/启用/禁用）。</summary>
    event EventHandler<PluginDescriptor>? PluginStateChanged;

    /// <summary>判断插件是否处于启用状态。</summary>
    bool IsEnabled(string pluginId);

    /// <summary>启用或禁用插件（持久化到清单，并即时关闭/恢复其 UI 部件）。</summary>
    bool SetEnabled(string pluginId, bool enabled);

    /// <summary>重新初始化插件（关闭后再次初始化，用于重置插件状态）。</summary>
    Task<bool> ReinitializeAsync(string pluginId);

    /// <summary>扫描插件目录，返回尚未加载的插件文件名。</summary>
    IReadOnlyList<string> ScanNewPluginFiles();

    /// <summary>插件加载完成后调用：执行各插件的 InitializeAsync。</summary>
    Task InitializeAsync(IServiceProvider serviceProvider, IConfiguration configuration);

    /// <summary>应用退出时调用：执行各插件的 ShutdownAsync。</summary>
    Task ShutdownAsync();

    /// <summary>重启应用（用于让新插件/启停变更生效）。</summary>
    void RestartApplication();
}

public class PluginManager : IPluginManager
{
    private readonly IServiceCollection _services;
    private readonly ILogger<PluginManager> _logger;
    private readonly List<PluginDescriptor> _plugins = new();
    private readonly List<string> _pendingRestart = new();
    private PluginCatalog _catalog = new();
    private IServiceProvider? _serviceProvider;
    private IConfiguration? _configuration;

    public PluginManager(
        IServiceCollection services,
        string pluginDirectory,
        ILoggerFactory? loggerFactory = null)
    {
        _services = services;
        PluginDirectory = pluginDirectory;
        _logger = (loggerFactory ?? NullLoggerFactory.Instance).CreateLogger<PluginManager>();
    }

    public IReadOnlyList<PluginDescriptor> Plugins => _plugins;

    public string PluginDirectory { get; }

    public bool RestartRequired => _pendingRestart.Count > 0;

    public IReadOnlyList<string> PendingRestartPlugins => _pendingRestart;

    public event EventHandler<PluginDescriptor>? PluginStateChanged;

    #region 加载

    /// <summary>扫描并加载插件（需在 BuildServiceProvider 之前调用）。</summary>
    public void LoadPlugins()
    {
        _plugins.Clear();
        _pendingRestart.Clear();

        if (!Directory.Exists(PluginDirectory))
        {
            _logger.LogInformation("插件目录不存在，已跳过插件加载：{Dir}", PluginDirectory);
            return;
        }

        _catalog = PluginCatalog.Load(Path.Combine(PluginDirectory, "plugins.json"));

        var candidates = Directory.GetFiles(PluginDirectory, "*.dll", SearchOption.TopDirectoryOnly)
            .Where(IsPluginCandidate)
            .ToList();

        // 第一轮：读取元数据与类型信息
        var loaded = new List<PluginDescriptor>();
        foreach (var file in candidates)
        {
            var descriptor = ProbePlugin(file);
            if (descriptor is not null)
                loaded.Add(descriptor);
        }

        // 第二轮：依赖排序（依赖缺失的插件延后到最后并标记）
        var ordered = OrderByDependencies(loaded);

        // 第三轮：实例化并注册服务
        foreach (var descriptor in ordered)
        {
            ApplyCatalogState(descriptor);

            if (!descriptor.Enabled)
            {
                descriptor.State = PluginState.Disabled;
                _plugins.Add(descriptor);
                _logger.LogInformation("插件已禁用，跳过加载：{Name} ({Id})", descriptor.Name, descriptor.Id);
                continue;
            }

            if (!Instantiate(descriptor)) continue;

            try
            {
                descriptor.Instance!.ConfigureServices(_services);
            }
            catch (Exception ex)
            {
                descriptor.State = PluginState.Faulted;
                descriptor.Error = $"注册服务失败：{ex.Message}";
                _logger.LogError(ex, "插件 {Name} 注册服务失败", descriptor.Name);
            }

            _plugins.Add(descriptor);
        }

        _catalog.Save();
    }

    private bool IsPluginCandidate(string file)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        if (string.IsNullOrWhiteSpace(name)) return false;

        // 排除宿主与依赖程序集（它们同样会被复制到输出目录）
        var skipPrefixes = new[] { "WhTechGP.Application", "WhTechGP.Domain", "WhTechGP.Infrastructure", "WhTechGP.Docking", "WhTechGP.Presentation" };
        return !skipPrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>加载单个插件程序集并读取元数据（不实例化）。</summary>
    private PluginDescriptor? ProbePlugin(string assemblyPath)
    {
        try
        {
            // UI 插件必须加载进「默认」AssemblyLoadContext，不能用独立的可收集 ALC。
            //
            // 原因：WPF 的 XAML 是嵌在程序集里的 BAML 资源，运行时由 Application.LoadComponent
            // 按 pack://application:,,,/{程序集名};component/{路径} 解析。这条解析链内部固定
            // 走「默认上下文」（Assembly.Load + ResourceAssembly 缓存），看不到独立 ALC 里的
            // 程序集。把含 XAML 的插件放进独立 ALC 的后果是：
            //   1) 所有 ResourceDictionary 引用（pack://.../Common/Themes/WcsStyles.xaml）取不到 → 页面空白；
            //   2) 任何 Window/UserControl 构造时 InitializeComponent 抛
            //      「不具有由 URI 识别的资源」→ UI 线程未处理异常 → 界面卡死。
            // 这是 WPF 插件系统的硬约束：UI 程序集必须与宿主同一加载上下文。
            // 非 UI 插件（纯逻辑/服务）仍可用独立 ALC 隔离，这里按是否含 WPF 类型判定。
            var (assembly, context) = LoadAssembly(assemblyPath);

            var pluginTypes = GetLoadableTypes(assembly)
                .Where(t => typeof(IPlugin).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface)
                .ToList();

            if (pluginTypes.Count == 0)
                return null;

            var type = pluginTypes[0];
            var attribute = PluginAttribute.From(type);
            var fileInfo = new FileInfo(assemblyPath);

            var descriptor = new PluginDescriptor
            {
                Id = attribute?.Id ?? type.FullName ?? Path.GetFileNameWithoutExtension(assemblyPath),
                Name = attribute?.Name ?? Path.GetFileNameWithoutExtension(assemblyPath),
                Version = attribute?.Version ?? (assembly.GetName().Version?.ToString() ?? "1.0.0"),
                Description = attribute?.Description ?? string.Empty,
                Author = attribute?.Author ?? string.Empty,
                Icon = attribute?.Icon,
                LoadOrder = attribute?.LoadOrder ?? 100,
                Dependencies = attribute?.GetDependencies() ?? Array.Empty<string>(),
                AssemblyPath = assemblyPath,
                FileName = fileInfo.Name,
                FileSize = fileInfo.Length,
                ModifiedAt = fileInfo.LastWriteTime,
                Assembly = assembly,
                PluginType = type,
                LoadContext = context,
            };

            _logger.LogInformation("发现插件：{Name} ({Id}) v{Version}", descriptor.Name, descriptor.Id, descriptor.Version);
            return descriptor;
        }
        catch (Exception ex)
        {
            var descriptor = new PluginDescriptor
            {
                Id = Path.GetFileNameWithoutExtension(assemblyPath),
                Name = Path.GetFileNameWithoutExtension(assemblyPath),
                AssemblyPath = assemblyPath,
                FileName = Path.GetFileName(assemblyPath),
                State = PluginState.Faulted,
                Error = $"程序集探测失败：{ex.Message}",
            };
            _plugins.Add(descriptor);
            _logger.LogError(ex, "插件程序集探测失败：{File}", assemblyPath);
            return null;
        }
    }

    /// <summary>
    /// 按插件是否含 WPF UI 决定加载上下文。
    /// <para>
    /// 含 XAML（引用 PresentationFramework）的插件必须交给默认上下文，否则
    /// pack:// 资源 URI 无法解析；纯逻辑插件依旧用可收集 ALC，保留卸载能力。
    /// </para>
    /// </summary>
    private static (Assembly Assembly, PluginLoadContext? Context) LoadAssembly(string assemblyPath)
    {
        if (RequiresDefaultContext(assemblyPath))
        {
            // LoadFrom 会把程序集登记到默认上下文，pack:// 解析链即可找到它
            return (Assembly.LoadFrom(assemblyPath), null);
        }

        var context = new PluginLoadContext(assemblyPath);
        return (context.LoadFromAssemblyPath(assemblyPath), context);
    }

    /// <summary>
    /// 判断程序集是否为 WPF UI 插件（引用了 WPF 表现层）。
    /// <para>
    /// 用 <see cref="AssemblyName.GetAssemblyName"/> + 元数据引用表判断，避免为了
    /// 看一眼引用关系就把程序集加载进来（那样即使判为 UI 也已经进了错误上下文）。
    /// </para>
    /// </summary>
    private static bool RequiresDefaultContext(string assemblyPath)
    {
        try
        {
            // 说明：这里曾有一条「WhTechGP.Plugins.Wcs.Common 一律走默认上下文」的特判。
            // WCS 的 9 个工程合并为单个 WhTechGP.Plugins.Wcs 后，它自己就含 XAML、
            // 引用表里必然出现 PresentationFramework，下面的通用判定足以覆盖，
            // 因此该特判已移除。
            foreach (var reference in ReadAssemblyReferences(assemblyPath))
            {
                if (reference is "PresentationFramework" or "PresentationCore" or "WindowsBase")
                    return true;
            }
        }
        catch
        {
            // 读不出引用关系时保守处理：交给默认上下文，优先保证 UI 可用
            return true;
        }

        return false;
    }

    /// <summary>用 <see cref="System.Reflection.Metadata"/> 读取程序集的元数据引用表（不加载程序集）。</summary>
    private static IEnumerable<string> ReadAssemblyReferences(string assemblyPath)
    {
        var result = new List<string>();

        try
        {
            using var stream = File.OpenRead(assemblyPath);
            using var reader = new PEReader(stream);
            var metadata = reader.GetMetadataReader();

            foreach (var handle in metadata.AssemblyReferences)
            {
                var reference = metadata.GetAssemblyReference(handle);
                result.Add(metadata.GetString(reference.Name));
            }
        }
        catch
        {
            // 读不到就当没有任何引用，由调用方的保守分支兜底
        }

        return result;
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t is not null)!;
        }
    }

    private static List<PluginDescriptor> OrderByDependencies(List<PluginDescriptor> plugins)
    {
        var ordered = new List<PluginDescriptor>();
        var remaining = new List<PluginDescriptor>(plugins);
        var guard = 0;

        while (remaining.Count > 0 && guard++ < plugins.Count + 1)
        {
            var ready = remaining
                .Where(p => p.Dependencies.All(d => ordered.Any(o => string.Equals(o.Id, d, StringComparison.OrdinalIgnoreCase))))
                .OrderBy(p => p.LoadOrder)
                .ThenBy(p => p.Name)
                .ToList();

            if (ready.Count == 0)
            {
                // 存在无法满足的依赖：剩余插件标记为错误并追加到末尾
                foreach (var p in remaining)
                {
                    p.State = PluginState.Faulted;
                    p.Error = $"依赖的插件未找到或未启用：{string.Join(", ", p.Dependencies)}";
                    ordered.Add(p);
                }

                break;
            }

            foreach (var p in ready)
            {
                ordered.Add(p);
                remaining.Remove(p);
            }
        }

        return ordered;
    }

    private void ApplyCatalogState(PluginDescriptor descriptor)
    {
        var entry = _catalog.GetOrAdd(descriptor);
        descriptor.Enabled = entry.Enabled;
        descriptor.IsNew = entry.LastLoadedAt is null;
        if (entry.LoadOrder != descriptor.LoadOrder && entry.LoadOrder != 100)
            descriptor.LoadOrder = entry.LoadOrder;
    }

    private bool Instantiate(PluginDescriptor descriptor)
    {
        try
        {
            if (descriptor.PluginType is null)
                throw new InvalidOperationException("未解析到插件类型。");

            var instance = (IPlugin)Activator.CreateInstance(descriptor.PluginType)!;

            // 以接口实现中的属性为准补全元数据
            descriptor.Instance = instance;

            // 关键：把插件实例按它实现的平台契约注册进容器。
            // 之前只在 descriptor 里留了实例，导致 IEnumerable<IDockContributor> /
            // IEnumerable<IMenuContributor> 等注入点永远是空的：视觉域面板定义注册 0 个，
            // 菜单里所有 pane: 项点击后都「点了没反应」。
            foreach (var contract in descriptor.PluginType.GetInterfaces())
            {
                if (contract == typeof(IPlugin)) continue;
                var ns = contract.Namespace ?? string.Empty;
                if (!ns.StartsWith("WhTechGP.", StringComparison.Ordinal)) continue;
                _services.AddSingleton(contract, instance);
            }
            if (string.IsNullOrWhiteSpace(descriptor.Id)) descriptor.Id = instance.Id;
            if (string.IsNullOrWhiteSpace(descriptor.Name)) descriptor.Name = instance.Name;
            if (string.IsNullOrWhiteSpace(descriptor.Version)) descriptor.Version = instance.Version;
            if (string.IsNullOrWhiteSpace(descriptor.Description)) descriptor.Description = instance.Description;
            if (string.IsNullOrWhiteSpace(descriptor.Author)) descriptor.Author = instance.Author;
            if (descriptor.Icon is null) descriptor.Icon = instance.Icon;

            descriptor.State = PluginState.Loaded;

            var entry = _catalog.GetOrAdd(descriptor);
            entry.LastLoadedAt = DateTime.Now;
            entry.LastError = null;

            _logger.LogInformation("已加载插件：{Name} ({Id}) v{Version}", descriptor.Name, descriptor.Id, descriptor.Version);
            PluginStateChanged?.Invoke(this, descriptor);
            return true;
        }
        catch (Exception ex)
        {
            descriptor.State = PluginState.Faulted;
            descriptor.Error = $"实例化失败：{ex.Message}";
            var entry = _catalog.GetOrAdd(descriptor);
            entry.LastError = descriptor.Error;
            _plugins.Add(descriptor);
            _logger.LogError(ex, "插件实例化失败：{Name}", descriptor.Name);
            PluginStateChanged?.Invoke(this, descriptor);
            return false;
        }
    }

    #endregion

    #region 生命周期

    public async Task InitializeAsync(IServiceProvider serviceProvider, IConfiguration configuration)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;

        var hostVersion = typeof(PluginManager).Assembly.GetName().Version?.ToString() ?? "1.0.0";
        var root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WhTechGP", "Plugins");

        foreach (var descriptor in _plugins.Where(p => p.State == PluginState.Loaded && p.Instance is not null))
        {
            var logger = serviceProvider.GetService<ILoggerFactory>()?.CreateLogger($"Plugin.{descriptor.Id}")
                         ?? NullLogger.Instance;

            var context = new PluginContext(
                serviceProvider,
                configuration,
                logger,
                hostVersion,
                PluginDirectory,
                Path.Combine(root, descriptor.Id),
                descriptor);

            try
            {
                await descriptor.Instance!.InitializeAsync(context).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                descriptor.Error = $"初始化失败：{ex.Message}";
                _logger.LogError(ex, "插件 {Name} 初始化失败", descriptor.Name);
            }
        }
    }

    public async Task ShutdownAsync()
    {
        foreach (var descriptor in _plugins.Where(p => p.Instance is not null && p.State != PluginState.Disabled))
        {
            try
            {
                await descriptor.Instance!.ShutdownAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "插件 {Name} 关闭异常", descriptor.Name);
            }
        }
    }

    public async Task<bool> ReinitializeAsync(string pluginId)
    {
        var descriptor = _plugins.FirstOrDefault(p => string.Equals(p.Id, pluginId, StringComparison.OrdinalIgnoreCase));
        if (descriptor?.Instance is null || descriptor.State != PluginState.Loaded) return false;

        try
        {
            await descriptor.Instance.ShutdownAsync().ConfigureAwait(false);
            descriptor.Error = null;

            if (_serviceProvider is not null && _configuration is not null)
            {
                var logger = _serviceProvider.GetService<ILoggerFactory>()?.CreateLogger($"Plugin.{descriptor.Id}")
                             ?? NullLogger.Instance;
                var context = new PluginContext(
                    _serviceProvider,
                    _configuration,
                    logger,
                    typeof(PluginManager).Assembly.GetName().Version?.ToString() ?? "1.0.0",
                    PluginDirectory,
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "WhTechGP", "Plugins", descriptor.Id),
                    descriptor);

                await descriptor.Instance.InitializeAsync(context).ConfigureAwait(false);
            }

            PluginStateChanged?.Invoke(this, descriptor);
            return true;
        }
        catch (Exception ex)
        {
            descriptor.Error = $"重新初始化失败：{ex.Message}";
            PluginStateChanged?.Invoke(this, descriptor);
            return false;
        }
    }

    #endregion

    #region 启用/禁用与扫描

    public bool IsEnabled(string pluginId)
    {
        var descriptor = _plugins.FirstOrDefault(p => string.Equals(p.Id, pluginId, StringComparison.OrdinalIgnoreCase));
        return descriptor?.Enabled ?? _catalog.Find(pluginId)?.Enabled ?? true;
    }

    public bool SetEnabled(string pluginId, bool enabled)
    {
        var descriptor = _plugins.FirstOrDefault(p => string.Equals(p.Id, pluginId, StringComparison.OrdinalIgnoreCase));
        if (descriptor is null) return false;

        descriptor.Enabled = enabled;
        var entry = _catalog.GetOrAdd(descriptor);
        entry.Enabled = enabled;
        _catalog.Save();

        if (enabled)
        {
            if (descriptor.State is PluginState.Loaded)
            {
                descriptor.State = PluginState.Loaded;
            }
            else
            {
                // 本次运行未加载该插件，需要重启后生效
                descriptor.State = PluginState.Discovered;
                if (!_pendingRestart.Contains(descriptor.Name))
                    _pendingRestart.Add(descriptor.Name);
            }
        }
        else
        {
            descriptor.State = PluginState.Disabled;
            _pendingRestart.Remove(descriptor.Name);

            if (descriptor.Instance is not null)
            {
                try
                {
                    // 同步阻塞等待插件关闭，但用 Task.Run 把 ShutdownAsync 调度到线程池：
                    // 若插件内部 await 后回到捕获的 UI SynchronizationContext，直接 GetResult() 会死锁；
                    // 线程池线程没有 UI 上下文，await 后的 continuation 也回到线程池，避免卡死。
                    Task.Run(() => descriptor.Instance!.ShutdownAsync()).GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "插件 {Name} 关闭异常", descriptor.Name);
                }
            }
        }

        PluginStateChanged?.Invoke(this, descriptor);
        return true;
    }

    public IReadOnlyList<string> ScanNewPluginFiles()
    {
        if (!Directory.Exists(PluginDirectory)) return Array.Empty<string>();

        var known = _plugins.Select(p => p.FileName).Where(n => n is not null).Select(n => n!).ToList();

        return Directory.GetFiles(PluginDirectory, "*.dll", SearchOption.TopDirectoryOnly)
            .Where(IsPluginCandidate)
            .Where(f => !known.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase))
            .Select(Path.GetFileName)
            .ToList()!;
    }

    public void RestartApplication()
    {
        var executable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executable)) return;

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(executable)
        {
            UseShellExecute = true,
            WorkingDirectory = AppContext.BaseDirectory,
        });

        System.Windows.Application.Current?.Shutdown();
    }

    #endregion
}
