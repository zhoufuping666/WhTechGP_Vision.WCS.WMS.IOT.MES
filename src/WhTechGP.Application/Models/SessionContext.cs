using WhTechGP.Domain.Entities;

namespace WhTechGP.Application.Models;

/// <summary>
/// 当前登录会话信息。
/// </summary>
public class SessionContext
{
    public User? CurrentUser { get; set; }

    public List<Role> Roles { get; set; } = new();

    public bool IsAuthenticated => CurrentUser is not null;

    /// <summary>是否为超级管理员（角色码含 admin）。</summary>
    public bool IsAdmin => Roles.Any(r => string.Equals(r.RoleCode, "admin", StringComparison.OrdinalIgnoreCase));

    public void Clear()
    {
        CurrentUser = null;
        Roles.Clear();
    }
}
