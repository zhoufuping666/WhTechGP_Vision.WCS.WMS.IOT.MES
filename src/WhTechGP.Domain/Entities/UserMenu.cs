using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities;

/// <summary>
/// 用户直授菜单（用户菜单权限的额外通道，与角色菜单取并集）。
/// </summary>
[Table("user_menus")]
public class UserMenu
{
    [Key]
    [IgnoreInsert]
    public long Id { get; set; }

    public long UserId { get; set; }
    public long MenuId { get; set; }
}
