using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities;

[Table("user_roles")]
public class UserRole
{
    [Key]
    [IgnoreInsert]
    public long Id { get; set; }

    public long UserId { get; set; }
    public long RoleId { get; set; }
}
