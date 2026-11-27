using System.IO;
using WhTechGP.Domain.Common;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Infrastructure.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Application.Services;

/// <summary>
/// 用户管理服务：用户的完整生命周期 + 角色分配 + 菜单权限分配。
/// <para>
/// 菜单权限两种模式：
/// <list type="bullet">
/// <item><b>并集模式</b>（默认，MenuOverride=false）：角色菜单 ∪ 直授菜单，适合「岗位 + 少量特批」；</item>
/// <item><b>覆盖模式</b>（MenuOverride=true）：只看直授菜单，适合「临时账号只给两个页面」。</item>
/// </list>
/// </para>
/// </summary>
public interface IUserManagementService
{
    Task<IReadOnlyList<User>> GetAllUsersAsync();

    Task<IReadOnlyList<Role>> GetAllRolesAsync();

    Task<IReadOnlyList<Menu>> GetAllMenusAsync();

    Task<IReadOnlyList<long>> GetUserRoleIdsAsync(long userId);

    Task<IReadOnlyList<long>> GetUserMenuIdsAsync(long userId);

    /// <summary>用户是否处于「直授菜单覆盖角色菜单」模式。</summary>
    Task<bool> GetMenuOverrideAsync(long userId);

    Task<OperationResult<User>> CreateUserAsync(string userName, string displayName, string password,
        string? email = null, IEnumerable<long>? roleIds = null, IEnumerable<long>? menuIds = null);

    /// <summary>更新基本资料（显示名 / 邮箱 / 启用状态 / 头像）。</summary>
    Task<OperationResult> UpdateUserAsync(User user);

    Task<OperationResult> SetUserRolesAsync(long userId, IEnumerable<long> roleIds);

    /// <summary>
    /// 设置直授菜单。
    /// <paramref name="overrideRoleMenus"/> 为 true 时切换为覆盖模式，false 时回到并集模式。
    /// </summary>
    Task<OperationResult> SetUserMenusAsync(long userId, IEnumerable<long> menuIds, bool overrideRoleMenus);

    /// <summary>启用 / 禁用账号（禁用后无法登录）。</summary>
    Task<OperationResult> SetUserEnabledAsync(long userId, bool enabled);

    /// <summary>管理员重置指定用户密码。</summary>
    Task<OperationResult> ResetPasswordAsync(long userId, string newPassword);

    /// <summary>用户自行修改密码（需验证旧密码）。</summary>
    Task<OperationResult> ChangePasswordAsync(long userId, string oldPassword, string newPassword);

    /// <summary>删除用户。禁止删除自己与最后一个管理员。</summary>
    Task<OperationResult> DeleteUserAsync(long userId);

    /// <summary>弱口令检测（长度 / 复杂度），供界面给出即时提示。</summary>
    PasswordStrength EvaluatePassword(string password);
}

/// <summary>口令强度。</summary>
public enum PasswordStrength
{
    TooShort = 0,
    Weak = 1,
    Medium = 2,
    Strong = 3,
}

public class UserManagementService : IUserManagementService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IAuthService _authService;
    private readonly IAuditService? _auditService;

    public UserManagementService(
        IServiceScopeFactory scopeFactory,
        IAuthService authService,
        IAuditService? auditService = null)
    {
        _scopeFactory = scopeFactory;
        _authService = authService;
        _auditService = auditService;
    }

    public async Task<IReadOnlyList<User>> GetAllUsersAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        return (await repo.GetAllAsync()).ToList();
    }

    public async Task<IReadOnlyList<Role>> GetAllRolesAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IRoleRepository>();
        return (await repo.GetAllRolesAsync()).ToList();
    }

    public async Task<IReadOnlyList<Menu>> GetAllMenusAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IMenuRepository>();
        return (await repo.GetAllMenusAsync()).ToList();
    }

    public async Task<IReadOnlyList<long>> GetUserRoleIdsAsync(long userId)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        return (await repo.GetRoleIdsByUserIdAsync(userId)).ToList();
    }

    public async Task<IReadOnlyList<long>> GetUserMenuIdsAsync(long userId)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        return (await repo.GetMenuIdsByUserIdAsync(userId)).ToList();
    }

    public async Task<bool> GetMenuOverrideAsync(long userId)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        return await repo.GetMenuOverrideAsync(userId);
    }

    public async Task<OperationResult<User>> CreateUserAsync(string userName, string displayName, string password,
        string? email = null, IEnumerable<long>? roleIds = null, IEnumerable<long>? menuIds = null)
    {
        userName = userName?.Trim() ?? string.Empty;
        displayName = displayName?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(userName)) return OperationResult.Fail<User>("用户名不能为空");
        if (string.IsNullOrWhiteSpace(displayName)) return OperationResult.Fail<User>("显示名不能为空");
        if (EvaluatePassword(password) == PasswordStrength.TooShort)
            return OperationResult.Fail<User>("密码至少 6 位");

        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        if (await repo.GetByUserNameAsync(userName) is not null)
            return OperationResult.Fail<User>($"用户名「{userName}」已存在");

        uow.BeginTransaction();
        try
        {
            var user = new User
            {
                UserName = userName,
                DisplayName = displayName,
                PasswordHash = AuthService.HashPassword(password),
                Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
                IsEnabled = true,
                CreatedAt = DateTime.Now,
            };

            var id = await repo.InsertAsync(user);
            user.Id = id;

            if (roleIds is not null)
                await repo.SetUserRolesAsync(id, roleIds);

            if (menuIds is not null && menuIds.Any())
            {
                await repo.SetUserMenusAsync(id, menuIds);
                await repo.SetMenuOverrideAsync(id, true);
            }

            await uow.CommitAsync();

            await AuditAsync("Create", "users", id, $"创建用户 {userName}");
            return OperationResult.Ok(user);
        }
        catch (Exception ex)
        {
            await uow.RollbackAsync();
            return OperationResult.Fail<User>("添加用户失败：" + ex.Message);
        }
    }

    public async Task<OperationResult> UpdateUserAsync(User user)
    {
        if (user is null) return OperationResult.Fail("用户不能为空");
        if (string.IsNullOrWhiteSpace(user.DisplayName)) return OperationResult.Fail("显示名不能为空");

        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        try
        {
            var existing = await repo.GetByIdAsync(user.Id);
            if (existing is null) return OperationResult.Fail("用户不存在");

            existing.DisplayName = user.DisplayName.Trim();
            existing.Email = string.IsNullOrWhiteSpace(user.Email) ? null : user.Email.Trim();
            existing.IsEnabled = user.IsEnabled;
            existing.Avatar = user.Avatar;

            await repo.UpdateAsync(existing);
            await AuditAsync("Update", "users", user.Id, $"修改用户 {existing.UserName}");
            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            return OperationResult.Fail("更新用户失败：" + ex.Message);
        }
    }

    public async Task<OperationResult> SetUserRolesAsync(long userId, IEnumerable<long> roleIds)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        uow.BeginTransaction();
        try
        {
            await repo.SetUserRolesAsync(userId, roleIds);
            await uow.CommitAsync();

            await AuditAsync("Update", "user_roles", userId, "更新用户角色");
            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            await uow.RollbackAsync();
            return OperationResult.Fail("设置角色失败：" + ex.Message);
        }
    }

    public async Task<OperationResult> SetUserMenusAsync(long userId, IEnumerable<long> menuIds, bool overrideRoleMenus)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        uow.BeginTransaction();
        try
        {
            await repo.SetUserMenusAsync(userId, menuIds);
            await repo.SetMenuOverrideAsync(userId, overrideRoleMenus);
            await uow.CommitAsync();

            await AuditAsync("Update", "user_menus", userId,
                overrideRoleMenus ? "设置用户直授菜单（覆盖角色）" : "设置用户附加菜单（并集）");
            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            await uow.RollbackAsync();
            return OperationResult.Fail("设置菜单权限失败：" + ex.Message);
        }
    }

    public async Task<OperationResult> SetUserEnabledAsync(long userId, bool enabled)
    {
        var current = _authService.Session.CurrentUser;
        if (current is not null && current.Id == userId && !enabled)
            return OperationResult.Fail("不能禁用当前登录的账号");

        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        try
        {
            var user = await repo.GetByIdAsync(userId);
            if (user is null) return OperationResult.Fail("用户不存在");

            // 不允许把最后一个管理员禁用掉，否则系统会失去维护入口
            if (!enabled && await IsLastAdminAsync(userId))
                return OperationResult.Fail("该账号是最后一个启用中的管理员，不能禁用");

            user.IsEnabled = enabled;
            await repo.UpdateAsync(user);

            await AuditAsync("Update", "users", userId, (enabled ? "启用" : "禁用") + $"用户 {user.UserName}");
            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            return OperationResult.Fail("操作失败：" + ex.Message);
        }
    }

    public async Task<OperationResult> ResetPasswordAsync(long userId, string newPassword)
    {
        if (EvaluatePassword(newPassword) == PasswordStrength.TooShort)
            return OperationResult.Fail("新密码至少 6 位");

        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        try
        {
            var user = await repo.GetByIdAsync(userId);
            if (user is null) return OperationResult.Fail("用户不存在");

            user.PasswordHash = AuthService.HashPassword(newPassword);
            await repo.UpdateAsync(user);

            await AuditAsync("Update", "users", userId, $"重置用户 {user.UserName} 的密码");
            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            return OperationResult.Fail("重置密码失败：" + ex.Message);
        }
    }

    public async Task<OperationResult> ChangePasswordAsync(long userId, string oldPassword, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(oldPassword)) return OperationResult.Fail("请输入原密码");
        if (EvaluatePassword(newPassword) == PasswordStrength.TooShort)
            return OperationResult.Fail("新密码至少 6 位");

        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        var user = await repo.GetByIdAsync(userId);
        if (user is null) return OperationResult.Fail("用户不存在");

        if (!PasswordHasher.Verify(oldPassword, user.PasswordHash, out _))
            return OperationResult.Fail("原密码不正确");

        user.PasswordHash = AuthService.HashPassword(newPassword);
        await repo.UpdateAsync(user);

        await AuditAsync("Update", "users", userId, "修改自己的密码");
        return OperationResult.Ok();
    }

    public async Task<OperationResult> DeleteUserAsync(long userId)
    {
        var current = _authService.Session.CurrentUser;
        if (current is not null && current.Id == userId)
            return OperationResult.Fail("不能删除当前登录的账号");

        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        try
        {
            var user = await repo.GetByIdAsync(userId);
            if (user is null) return OperationResult.Fail("用户不存在");

            if (await IsLastAdminAsync(userId))
                return OperationResult.Fail("该账号是最后一个管理员，不能删除");

            uow.BeginTransaction();

            await repo.SetUserRolesAsync(userId, Array.Empty<long>());
            await repo.SetUserMenusAsync(userId, Array.Empty<long>());
            await repo.DeleteAsync(userId);

            await uow.CommitAsync();

            await AuditAsync("Delete", "users", userId, $"删除用户 {user.UserName}");
            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            await uow.RollbackAsync();
            return OperationResult.Fail("删除用户失败：" + ex.Message);
        }
    }

    public PasswordStrength EvaluatePassword(string password) => EvaluateStrength(password);

    /// <summary>静态版口令强度检测：无注入场景（如登录窗口）可直接调用。</summary>
    public static PasswordStrength EvaluateStrength(string password)
    {
        // 长度门槛必须独立判定：只算复杂度分的话，
        // "123" 这种 3 位密码也能拿到分，TooShort 永远返回不了，
        // 于是 CreateUser/ResetPassword 里的「至少 6 位」校验形同虚设。
        if (string.IsNullOrEmpty(password) || password.Length < 6)
            return PasswordStrength.TooShort;

        var score = 0;
        if (password.Length >= 10) score++;
        if (password.Any(char.IsUpper) && password.Any(char.IsLower)) score++;
        if (password.Any(char.IsDigit)) score++;
        if (password.Any(c => !char.IsLetterOrDigit(c))) score++;

        return score switch
        {
            >= 3 => PasswordStrength.Strong,
            2 => PasswordStrength.Medium,
            _ => PasswordStrength.Weak,
        };
    }

    /// <summary>判断某用户是否为「最后一个启用中的管理员」。</summary>
    private async Task<bool> IsLastAdminAsync(long userId)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        var roles = (await repo.GetRolesAsync(userId)).ToList();
        if (!roles.Any(r => string.Equals(r.RoleCode, "admin", StringComparison.OrdinalIgnoreCase)))
            return false;

        var users = (await repo.GetAllAsync()).Where(u => u.IsEnabled).ToList();
        var adminCount = 0;

        foreach (var u in users)
        {
            var r = await repo.GetRolesAsync(u.Id);
            if (r.Any(x => string.Equals(x.RoleCode, "admin", StringComparison.OrdinalIgnoreCase)))
                adminCount++;

            if (adminCount > 1) return false;
        }

        return adminCount <= 1;
    }

    private async Task AuditAsync(string action, string entity, long? id, string description)
    {
        if (_auditService is null) return;

        try
        {
            await _auditService.LogAsync(action, entity, id?.ToString(), description);
        }
        catch
        {
            // 审计失败不影响主流程
        }
    }
}
