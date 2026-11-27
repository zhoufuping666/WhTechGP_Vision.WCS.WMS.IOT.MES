using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities;

[Table("role_menus")]
public class RoleMenu
{
    [Key]
    [IgnoreInsert]
    public long Id { get; set; }

    public long RoleId { get; set; }
    public long MenuId { get; set; }
}
