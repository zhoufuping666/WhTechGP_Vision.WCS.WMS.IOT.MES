using System.IO;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Plugins;

/// <summary>
/// 插件上下文：在插件初始化时由宿主提供，用于访问服务、配置、日志与插件私有目录。
/// </summary>
public interface IPluginContext
{
    /// <summary>宿主服务容器（根容器）。</summary>
    IServiceProvider Services { get; }

    /// <summary>应用配置。</summary>
    IConfiguration Configuration { get; }

    /// <summary>插件日志器。</summary>
    ILogger Logger { get; }

    /// <summary>宿主版本号。</summary>
    string HostVersion { get; }

    /// <summary>插件程序集所在目录。</summary>
    string PluginDirectory { get; }

    /// <summary>插件私有数据目录（自动创建，形如 AppData/Plugins/{插件Id}）。</summary>
    string DataDirectory { get; }

    /// <summary>当前插件描述。</summary>
    PluginDescriptor Descriptor { get; }
}

/// <inheritdoc />
public sealed class PluginContext : IPluginContext
{
    public PluginContext(
        IServiceProvider services,
        IConfiguration configuration,
        ILogger logger,
        string hostVersion,
        string pluginDirectory,
        string dataDirectory,
        PluginDescriptor descriptor)
    {
        Services = services;
        Configuration = configuration;
        Logger = logger;
        HostVersion = hostVersion;
        PluginDirectory = pluginDirectory;
        DataDirectory = dataDirectory;
        Descriptor = descriptor;

        if (!string.IsNullOrWhiteSpace(dataDirectory) && !Directory.Exists(dataDirectory))
            Directory.CreateDirectory(dataDirectory);
    }

    public IServiceProvider Services { get; }
    public IConfiguration Configuration { get; }
    public ILogger Logger { get; }
    public string HostVersion { get; }
    public string PluginDirectory { get; }
    public string DataDirectory { get; }
    public PluginDescriptor Descriptor { get; }
}
