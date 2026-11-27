using System.Reflection;

namespace WhTechGP.Application.Plugins;

/// <summary>
/// 插件元数据特性（融合 WhTech的 PluginInfoAttribute）。
/// 宿主可在不实例化插件的情况下读取程序集中的插件信息，
/// 用于插件管理界面、依赖校验与加载顺序排序。
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class PluginAttribute : Attribute
{
    public PluginAttribute()
    {
    }

    /// <param name="id">插件唯一标识（建议使用程序集名）。</param>
    /// <param name="name">插件名称。</param>
    /// <param name="version">插件版本。</param>
    public PluginAttribute(string id, string name, string version)
    {
        Id = id;
        Name = name;
        Version = version;
    }

    /// <summary>插件唯一标识。</summary>
    public string? Id { get; set; }

    /// <summary>插件名称。</summary>
    public string? Name { get; set; }

    /// <summary>插件版本。</summary>
    public string? Version { get; set; }

    /// <summary>插件描述。</summary>
    public string? Description { get; set; }

    /// <summary>作者。</summary>
    public string? Author { get; set; }

    /// <summary>MaterialDesign 图标 Kind。</summary>
    public string? Icon { get; set; }

    /// <summary>加载顺序（越小越先加载）。</summary>
    public int LoadOrder { get; set; } = 100;

    /// <summary>依赖的插件 Id 列表（以分号或逗号分隔）。</summary>
    public string? Dependencies { get; set; }

    /// <summary>所需宿主最低版本（可空表示不限制）。</summary>
    public string? MinHostVersion { get; set; }

    /// <summary>拆分后的依赖 Id 列表。</summary>
    public IReadOnlyList<string> GetDependencies()
    {
        if (string.IsNullOrWhiteSpace(Dependencies)) return Array.Empty<string>();

        return Dependencies
            .Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>从类型上读取插件特性。</summary>
    public static PluginAttribute? From(Type type)
        => type.GetCustomAttribute<PluginAttribute>(false);

    /// <summary>从程序集中读取第一个插件特性。</summary>
    public static (PluginAttribute Attribute, Type Type)? From(Assembly assembly)
    {
        try
        {
            foreach (var type in assembly.GetTypes())
            {
                if (type.IsAbstract || type.IsInterface) continue;

                var attribute = From(type);
                if (attribute is not null)
                    return (attribute, type);
            }
        }
        catch (ReflectionTypeLoadException ex)
        {
            // 部分类型加载失败时，仍尝试从已加载成功的类型中查找
            foreach (var type in ex.Types)
            {
                if (type is null || type.IsAbstract || type.IsInterface) continue;

                var attribute = From(type);
                if (attribute is not null)
                    return (attribute, type);
            }
        }

        return null;
    }
}
