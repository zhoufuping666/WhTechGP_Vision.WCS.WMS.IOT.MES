using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities;

[Table("roles")]
public class Role
{
    [Key]
    [IgnoreInsert]
    public long Id { get; set; }

    /// <summary>角色编码（如 admin、user）</summary>
    public string RoleCode { get; set; } = string.Empty;

    /// <summary>角色名称</summary>
    public string RoleName { get; set; } = string.Empty;

    public string? Description { get; set; }
}
