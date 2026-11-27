using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities;

[Table("users")]
public class User
{
    [Key]
    [IgnoreInsert]
    public long Id { get; set; }

    /// <summary>登录账号</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>显示名称</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>密码哈希（演示用 MD5，生产环境请替换为 BCrypt/PBKDF2）</summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>邮箱</summary>
    public string? Email { get; set; }

    /// <summary>是否启用</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>头像（MaterialDesign 图标名或图片路径）</summary>
    public string? Avatar { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 菜单权限覆盖标志：true 表示使用自定义菜单权限（仅取 user_menus 直授菜单，
    /// 覆盖角色菜单）；false 表示使用角色菜单（∪ 直授菜单）。
    /// </summary>
    public bool MenuOverride { get; set; }
}
