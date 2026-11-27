namespace WhTechGP.Application.Plugins;

/// <summary>
/// 插件通过此服务向主程序贡献菜单项。
/// 插件菜单会与数据库菜单合并后统一做权限过滤。
/// </summary>
public interface IMenuContributor
{
    /// <summary>返回本插件提供的菜单定义。</summary>
    IEnumerable<MenuDefinition> GetMenus();
}

public class MenuDefinition
{
    /// <summary>唯一标识（用于与数据库 menu 记录关联）。</summary>
    public string Key { get; set; } = string.Empty;

    public long ParentId { get; set; }

    /// <summary>中文名（无资源键时的回退值）。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>英文名（无资源键时的回退值）。</summary>
    public string NameEn { get; set; } = string.Empty;

    /// <summary>
    /// 本地化资源键。插件可把词条放进自己的资源并由 <see cref="Services.IResourceProvider"/> 注册，
    /// 主程序切换语言时插件菜单名会跟着变。
    /// </summary>
    public string? ResourceKey { get; set; }

    /// <summary>WPF 视图类型全名。</summary>
    public string? WpfTypeName { get; set; }

    /// <summary>MaterialDesign 图标 Kind。</summary>
    public string? Icon { get; set; }

    public int Sort { get; set; }

    public bool IsPlugin { get; set; } = true;

    /// <summary>贡献该菜单的插件 Id（用于插件禁用时一并隐藏菜单）。</summary>
    public string? PluginId { get; set; }
}
