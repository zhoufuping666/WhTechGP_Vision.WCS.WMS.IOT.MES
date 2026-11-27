using CommunityToolkit.Mvvm.ComponentModel;

namespace WhTechGP.Application.Models;

/// <summary>
/// 抽屉式菜单导航项（树形结构）。
/// </summary>
public partial class NavigationItem : ObservableObject
{
    /// <summary>菜单 Id（数据库）。插件菜单为 0。</summary>
    public long Id { get; set; }

    public long ParentId { get; set; }

    /// <summary>中文名（无资源键时的回退值）。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>英文名（无资源键时的回退值）。</summary>
    public string NameEn { get; set; } = string.Empty;

    /// <summary>
    /// 本地化资源键。设置后显示名由语言服务解析，真正实现多语言一键切换；
    /// 未设置则退回 Name / NameEn 二选一。
    /// </summary>
    public string? ResourceKey { get; set; }

    /// <summary>当前语言下的显示名。</summary>
    [ObservableProperty]
    private string _displayName = string.Empty;

    /// <summary>反射打开的 WPF 视图类型全名。</summary>
    public string? WpfTypeName { get; set; }

    /// <summary>MaterialDesign 图标 Kind。</summary>
    public string? Icon { get; set; }

    public int Sort { get; set; }

    /// <summary>是否来自插件（用于「插件停用后菜单消失」）。</summary>
    public bool IsPlugin { get; set; }

    /// <summary>贡献该菜单的插件 Id。</summary>
    public string? PluginId { get; set; }

    public bool IsVisible { get; set; } = true;

    /// <summary>是否为分组节点（无 WpfTypeName）。</summary>
    public bool IsGroup => string.IsNullOrWhiteSpace(WpfTypeName);

    public List<NavigationItem> Children { get; set; } = new();

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isExpanded;

    /// <summary>菜单全路径（面包屑用，如「系统管理 / 用户管理」）。</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>是否为叶子节点（可点击打开页面）。</summary>
    public bool IsLeaf => !IsGroup;

    public override string ToString() => DisplayName;
}
