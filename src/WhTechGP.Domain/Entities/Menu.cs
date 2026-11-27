using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities;

[Table("menus")]
public class Menu
{
    [Key]
    [IgnoreInsert]
    public long Id { get; set; }

    /// <summary>父菜单 Id，0 表示顶级</summary>
    public long ParentId { get; set; }

    /// <summary>菜单显示名（中文）</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>菜单显示名（英文）</summary>
    public string NameEn { get; set; } = string.Empty;

    /// <summary>
    /// 本地化资源键（如 <c>Menu.UserManagement</c>）。
    /// 设置后显示名由语言服务解析，实现真正的多语言一键切换；
    /// 为空时按当前语言在 Name / NameEn 之间二选一（兼容旧数据）。
    /// </summary>
    public string? ResourceKey { get; set; }

    /// <summary>点击后反射打开的 WPF 页面类全名（空表示分组节点）</summary>
    public string? WpfTypeName { get; set; }

    /// <summary>MaterialDesign 图标 Kind 名称（如 Home、AccountGroup）</summary>
    public string? Icon { get; set; }

    /// <summary>排序号，越小越靠前</summary>
    public int Sort { get; set; }

    /// <summary>是否可见</summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>是否为插件提供的菜单</summary>
    public bool IsPlugin { get; set; }
}
