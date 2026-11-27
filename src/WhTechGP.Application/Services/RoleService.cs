using System.IO;
using Dapper;
using WhTechGP.Domain.Common;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Infrastructure.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Application.Services;

/// <summary>
/// 角色与授权服务：角色 CRUD + 角色菜单权限 + 角色操作权限码。
/// <para>
/// 权限模型（三层，逐级收紧）：
/// <list type="number">
/// <item>菜单权限：决定「能不能看见/打开这个页面」—— 角色菜单 ∪ 用户直授菜单（默认并集，可切换为直授覆盖）；</item>
/// <item>操作权限码：决定「能不能点这个按钮」—— <c>wcs.task.forceComplete</c> 这类细粒度控制，支持 <c>wcs.*</c> 通配；</item>
/// <item>超级权限：<c>*</c>，仅授予管理员角色。</item>
/// </list>
/// </para>
/// </summary>
public interface IRoleService
{
    Task<IReadOnlyList<Role>> GetAllRolesAsync();

    Task<OperationResult<Role>> CreateRoleAsync(string roleCode, string roleName, string? description = null);

    Task<OperationResult> UpdateRoleAsync(Role role);

    /// <summary>删除角色。内置 admin 与仍被用户引用的角色拒绝删除。</summary>
    Task<OperationResult> DeleteRoleAsync(long roleId);

    /// <summary>复制角色（含菜单与权限），用于快速创建相似岗位。</summary>
    Task<OperationResult<Role>> CopyRoleAsync(long sourceRoleId, string newCode, string newName);

    Task<IReadOnlyList<long>> GetRoleMenuIdsAsync(long roleId);

    Task<OperationResult> SetRoleMenusAsync(long roleId, IEnumerable<long> menuIds);

    Task<IReadOnlyList<string>> GetRolePermissionsAsync(long roleId);

    Task<OperationResult> SetRolePermissionsAsync(long roleId, IEnumerable<string> permissionCodes);

    /// <summary>角色下的用户数，用于删除前提示。</summary>
    Task<int> CountUsersAsync(long roleId);

    /// <summary>
    /// 可选权限码清单 = 目录内置 + 插件注册 + 库中历史值，保证旧数据不会在界面上「消失」。
    /// </summary>
    Task<IReadOnlyList<PermissionDefinition>> GetAvailablePermissionsAsync();
}

public class RoleService : IRoleService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IPermissionCatalog _catalog;
    private readonly IAuditService? _auditService;

    public RoleService(
        IServiceScopeFactory scopeFactory,
        IPermissionCatalog catalog,
        IAuditService? auditService = null)
    {
        _scopeFactory = scopeFactory;
        _catalog = catalog;
        _auditService = auditService;
    }

    public async Task<IReadOnlyList<Role>> GetAllRolesAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IRoleRepository>();
        return (await repo.GetAllRolesAsync()).ToList();
    }

    public async Task<OperationResult<Role>> CreateRoleAsync(string roleCode, string roleName, string? description = null)
    {
        roleCode = roleCode?.Trim() ?? string.Empty;
        roleName = roleName?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(roleCode)) return OperationResult.Fail<Role>("角色编码不能为空");
        if (string.IsNullOrWhiteSpace(roleName)) return OperationResult.Fail<Role>("角色名称不能为空");

        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IRoleRepository>();

        var exists = (await repo.GetAllRolesAsync())
            .Any(r => string.Equals(r.RoleCode, roleCode, StringComparison.OrdinalIgnoreCase));
        if (exists) return OperationResult.Fail<Role>($"角色编码「{roleCode}」已存在");

        var role = new Role { RoleCode = roleCode, RoleName = roleName, Description = description };

        try
        {
            var id = await repo.InsertAsync(role);
            role.Id = id;

            await AuditAsync("Create", "roles", id, $"创建角色 {roleCode}");
            return OperationResult.Ok(role);
        }
        catch (Exception ex)
        {
            return OperationResult.Fail<Role>("创建角色失败：" + ex.Message);
        }
    }

    public async Task<OperationResult> UpdateRoleAsync(Role role)
    {
        if (role is null) return OperationResult.Fail("角色不能为空");
        if (string.IsNullOrWhiteSpace(role.RoleName)) return OperationResult.Fail("角色名称不能为空");

        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IRoleRepository>();

        try
        {
            await repo.UpdateAsync(role);
            await AuditAsync("Update", "roles", role.Id, $"修改角色 {role.RoleCode}");
            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            return OperationResult.Fail("修改角色失败：" + ex.Message);
        }
    }

    public async Task<OperationResult> DeleteRoleAsync(long roleId)
    {
        using var scope = _scopeFactory.CreateScope();
        var roleRepo = scope.ServiceProvider.GetRequiredService<IRoleRepository>();
        var platformRepo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var role = (await roleRepo.GetAllRolesAsync()).FirstOrDefault(r => r.Id == roleId);
        if (role is null) return OperationResult.Fail("角色不存在");

        if (string.Equals(role.RoleCode, "admin", StringComparison.OrdinalIgnoreCase))
            return OperationResult.Fail("内置管理员角色不可删除");

        var users = await platformRepo.CountUsersInRoleAsync(roleId);
        if (users > 0) return OperationResult.Fail($"该角色下仍有 {users} 个用户，请先解除关联");

        uow.BeginTransaction();
        try
        {
            await platformRepo.SetRolePermissionsAsync(roleId, Array.Empty<string>());
            await platformRepo.SetRoleMenusAsync(roleId, Array.Empty<long>());
            await uow.Connection.ExecuteAsync(
                "DELETE FROM user_roles WHERE RoleId = @RoleId", new { RoleId = roleId }, uow.Transaction);

            await roleRepo.DeleteAsync(roleId);
            await uow.CommitAsync();

            await AuditAsync("Delete", "roles", roleId, $"删除角色 {role.RoleCode}");
            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            await uow.RollbackAsync();
            return OperationResult.Fail("删除角色失败：" + ex.Message);
        }
    }

    public async Task<OperationResult<Role>> CopyRoleAsync(long sourceRoleId, string newCode, string newName)
    {
        newCode = newCode?.Trim() ?? string.Empty;
        newName = newName?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(newCode)) return OperationResult.Fail<Role>("角色编码不能为空");
        if (string.IsNullOrWhiteSpace(newName)) return OperationResult.Fail<Role>("角色名称不能为空");

        using var scope = _scopeFactory.CreateScope();
        var roleRepo = scope.ServiceProvider.GetRequiredService<IRoleRepository>();
        var platformRepo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var source = (await roleRepo.GetAllRolesAsync()).FirstOrDefault(r => r.Id == sourceRoleId);
        if (source is null) return OperationResult.Fail<Role>("源角色不存在");

        var exists = (await roleRepo.GetAllRolesAsync())
            .Any(r => string.Equals(r.RoleCode, newCode, StringComparison.OrdinalIgnoreCase));
        if (exists) return OperationResult.Fail<Role>($"角色编码「{newCode}」已存在");

        // 注意：不能在事务内调用 CreateRoleAsync——它会 CreateScope 取新的连接，
        // 造成「创建角色」与「复制菜单/权限」分处两个事务：回滚时角色已提交、菜单/权限却回滚，
        // 产生孤儿角色。这里直接用同一 scope 的仓储插入，全部纳入同一个事务。
        var role = new Role { RoleCode = newCode, RoleName = newName, Description = source.Description };

        uow.BeginTransaction();
        try
        {
            var id = await roleRepo.InsertAsync(role);
            role.Id = id;

            var menus = await platformRepo.GetRoleMenuIdsAsync(sourceRoleId);
            await platformRepo.SetRoleMenusAsync(id, menus);

            var permissions = await platformRepo.GetRolePermissionsAsync(sourceRoleId);
            await platformRepo.SetRolePermissionsAsync(id, permissions);

            await uow.CommitAsync();

            await AuditAsync("Create", "roles", id, $"复制角色 {source.RoleCode} → {newCode}");
            return OperationResult.Ok(role);
        }
        catch (Exception ex)
        {
            await uow.RollbackAsync();
            return OperationResult.Fail<Role>("复制角色失败：" + ex.Message);
        }
    }

    public async Task<IReadOnlyList<long>> GetRoleMenuIdsAsync(long roleId)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();
        return await repo.GetRoleMenuIdsAsync(roleId);
    }

    public async Task<OperationResult> SetRoleMenusAsync(long roleId, IEnumerable<long> menuIds)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        uow.BeginTransaction();
        try
        {
            await repo.SetRoleMenusAsync(roleId, menuIds ?? Enumerable.Empty<long>());
            await uow.CommitAsync();

            await AuditAsync("Update", "role_menus", roleId, "更新角色菜单权限");
            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            await uow.RollbackAsync();
            return OperationResult.Fail("保存角色菜单权限失败：" + ex.Message);
        }
    }

    public async Task<IReadOnlyList<string>> GetRolePermissionsAsync(long roleId)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();
        return await repo.GetRolePermissionsAsync(roleId);
    }

    public async Task<OperationResult> SetRolePermissionsAsync(long roleId, IEnumerable<string> permissionCodes)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        uow.BeginTransaction();
        try
        {
            await repo.SetRolePermissionsAsync(roleId, permissionCodes ?? Enumerable.Empty<string>());
            await uow.CommitAsync();

            await AuditAsync("Update", "role_permissions", roleId, "更新角色操作权限");
            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            await uow.RollbackAsync();
            return OperationResult.Fail("保存角色操作权限失败：" + ex.Message);
        }
    }

    public async Task<int> CountUsersAsync(long roleId)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();
        return await repo.CountUsersInRoleAsync(roleId);
    }

    public async Task<IReadOnlyList<PermissionDefinition>> GetAvailablePermissionsAsync()
    {
        var result = _catalog.All.ToList();
        var known = new HashSet<string>(result.Select(x => x.Code), StringComparer.OrdinalIgnoreCase);

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();

            // 补上库里存在但目录里没有的历史权限码，避免管理员看不到已授予的权限
            foreach (var code in await repo.GetAllPermissionCodesAsync())
            {
                if (known.Add(code))
                    result.Add(new PermissionDefinition { Code = code, Group = "Legacy", Description = "历史权限码" });
            }
        }
        catch
        {
            // role_permissions 表不存在时忽略
        }

        return result
            .OrderBy(p => p.Group, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();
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
