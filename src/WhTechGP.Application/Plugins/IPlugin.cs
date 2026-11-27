using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Application.Plugins;

/// <summary>
/// 插件契约：所有插件程序集实现此接口，用于注册自身服务与声明菜单项。
/// （融合 WhTech的 ICommonPlugin 思想：声明式元数据 + 生命周期 + 部件贡献）
/// </summary>
public interface IPlugin
{
    /// <summary>插件唯一标识。</summary>
    string Id { get; }

    /// <summary>插件名称。</summary>
    string Name { get; }

    /// <summary>插件版本。</summary>
    string Version { get; }

    /// <summary>在此方法中向 DI 容器注册插件自身的服务、ViewModel、View 等。</summary>
    void ConfigureServices(IServiceCollection services);

    /// <summary>插件描述（可选）。</summary>
    string Description => string.Empty;

    /// <summary>插件作者（可选）。</summary>
    string Author => string.Empty;

    /// <summary>MaterialDesign 图标 Kind（可选）。</summary>
    string? Icon => null;

    /// <summary>加载顺序，数值越小越先加载（可选）。</summary>
    int LoadOrder => 100;

    /// <summary>依赖的插件 Id（可选）。</summary>
    IEnumerable<string> Dependencies => Array.Empty<string>();

    /// <summary>
    /// 插件初始化：在 DI 容器构建完成后调用，可在此执行数据初始化、订阅事件等。
    /// </summary>
    Task InitializeAsync(IPluginContext context) => Task.CompletedTask;

    /// <summary>插件关闭：在应用退出或插件被禁用时调用，用于释放资源。</summary>
    Task ShutdownAsync() => Task.CompletedTask;
}

/// <summary>插件运行状态。</summary>
public enum PluginState
{
    /// <summary>已发现但未被加载（可能处于禁用状态）。</summary>
    Discovered = 0,

    /// <summary>已加载并可用。</summary>
    Loaded = 1,

    /// <summary>加载失败。</summary>
    Faulted = 2,

    /// <summary>已被禁用（本次运行中关闭）。</summary>
    Disabled = 3,
}

/// <summary>
/// 加载后的插件描述信息。
/// </summary>
public class PluginDescriptor
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Version { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Author { get; set; } = string.Empty;

    public string? Icon { get; set; }

    public int LoadOrder { get; set; } = 100;

    public string AssemblyPath { get; set; } = string.Empty;

    public string? FileName { get; set; }

    public long FileSize { get; set; }

    public DateTime? ModifiedAt { get; set; }

    public PluginState State { get; set; } = PluginState.Discovered;

    public bool Enabled { get; set; } = true;

    /// <summary>失败或诊断信息。</summary>
    public string? Error { get; set; }

    public IPlugin? Instance { get; set; }

    public Type? PluginType { get; set; }

    public System.Reflection.Assembly? Assembly { get; set; }

    /// <summary>插件所在的程序集加载上下文（用于隔离与卸载）。</summary>
    internal PluginLoadContext? LoadContext { get; set; }

    public IReadOnlyList<string> Dependencies { get; set; } = Array.Empty<string>();

    /// <summary>是否为本次新发现（尚未在插件清单中记录）的插件。</summary>
    public bool IsNew { get; set; }
}
