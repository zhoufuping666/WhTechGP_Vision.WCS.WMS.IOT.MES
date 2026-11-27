namespace WhTechGP.Core.Identity;

/// <summary>
/// 当前用户上下文抽象（放在内核，避免基础设施层反向依赖应用层）。
/// 仓储自动填充审计字段、服务层记录操作人时统一从这里取。
/// </summary>
public interface ICurrentUserContext
{
    /// <summary>当前用户 Id（未登录为 null）。</summary>
    long? UserId { get; }

    /// <summary>当前用户名（未登录为 null）。</summary>
    string? UserName { get; }

    /// <summary>是否拥有指定权限码（按钮/操作级权限）。</summary>
    bool HasPermission(string permissionCode);

    /// <summary>当前租户（多租户场景）。</summary>
    string? TenantId { get; }
}

/// <summary>未登录时的默认实现（后台任务/设备通信线程使用）。</summary>
public sealed class SystemUserContext : ICurrentUserContext
{
    public static readonly SystemUserContext Instance = new();

    public long? UserId => null;

    public string? UserName => "SYSTEM";

    public string? TenantId => null;

    public bool HasPermission(string permissionCode) => true;
}
