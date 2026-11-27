using Dapper;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Data;

namespace WhTechGP.Infrastructure.Repositories;

/// <summary>
/// 用户仓储：提供用户相关定制查询。
/// </summary>
public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByUserNameAsync(string userName);
    Task<IEnumerable<Role>> GetRolesAsync(long userId);
    Task<IEnumerable<Menu>> GetMenusByUserIdAsync(long userId);
    Task<IEnumerable<Menu>> GetMenusByRoleIdsAsync(IEnumerable<long> roleIds);

    /// <summary>用户当前菜单权限 Id 集合（角色菜单 ∪ 直授菜单）。</summary>
    Task<IEnumerable<long>> GetMenuIdsByUserIdAsync(long userId);

    /// <summary>用户角色 Id 集合。</summary>
    Task<IEnumerable<long>> GetRoleIdsByUserIdAsync(long userId);

    /// <summary>覆盖式设置用户角色。</summary>
    Task SetUserRolesAsync(long userId, IEnumerable<long> roleIds);

    /// <summary>覆盖式设置用户直授菜单，并开启菜单权限覆盖标志。</summary>
    Task SetUserMenusAsync(long userId, IEnumerable<long> menuIds);

    /// <summary>设置用户菜单权限覆盖标志。</summary>
    Task SetMenuOverrideAsync(long userId, bool menuOverride);

    /// <summary>获取用户菜单权限覆盖标志。</summary>
    Task<bool> GetMenuOverrideAsync(long userId);
}

public class UserRepository : Repository<User>, IUserRepository
{
    public UserRepository(IUnitOfWork uow) : base(uow)
    {
    }

    public async Task<User?> GetByUserNameAsync(string userName)
    {
        return await QueryFirstOrDefaultAsync(
            $"SELECT * FROM users WHERE UserName = @UserName {_uow.Dialect.Limit(1)}",
            new { UserName = userName });
    }

    public async Task<IEnumerable<Role>> GetRolesAsync(long userId)
    {
        return await _uow.Connection.QueryAsync<Role>(
            @"SELECT r.* FROM roles r
              INNER JOIN user_roles ur ON ur.RoleId = r.Id
              WHERE ur.UserId = @UserId",
            new { UserId = userId },
            _uow.Transaction);
    }

    public async Task<IEnumerable<Menu>> GetMenusByUserIdAsync(long userId)
    {
        // 若用户设置了菜单权限覆盖，则只取直授菜单；否则角色菜单 ∪ 直授菜单。
        return await _uow.Connection.QueryAsync<Menu>(
            @"SELECT DISTINCT m.* FROM menus m
              WHERE m.IsVisible = 1 AND (
                  CASE WHEN (SELECT MenuOverride FROM users WHERE Id = @UserId) = 1
                    THEN m.Id IN (SELECT um.MenuId FROM user_menus um WHERE um.UserId = @UserId)
                    ELSE (m.Id IN (SELECT rm.MenuId FROM role_menus rm
                                   INNER JOIN user_roles ur ON ur.RoleId = rm.RoleId
                                   WHERE ur.UserId = @UserId)
                          OR m.Id IN (SELECT um.MenuId FROM user_menus um WHERE um.UserId = @UserId))
                  END
              )
              ORDER BY m.Sort ASC, m.Id ASC",
            new { UserId = userId },
            _uow.Transaction);
    }

    public async Task<IEnumerable<Menu>> GetMenusByRoleIdsAsync(IEnumerable<long> roleIds)
    {
        var ids = roleIds?.ToArray() ?? Array.Empty<long>();
        if (ids.Length == 0) return Array.Empty<Menu>();

        return await _uow.Connection.QueryAsync<Menu>(
            @"SELECT DISTINCT m.* FROM menus m
              INNER JOIN role_menus rm ON rm.MenuId = m.Id
              WHERE rm.RoleId IN @RoleIds AND m.IsVisible = 1
              ORDER BY m.Sort ASC, m.Id ASC",
            new { RoleIds = ids },
            _uow.Transaction);
    }

    public async Task<IEnumerable<long>> GetMenuIdsByUserIdAsync(long userId)
    {
        return await _uow.Connection.QueryAsync<long>(
            @"SELECT DISTINCT MenuId FROM (
                  SELECT rm.MenuId FROM role_menus rm
                  INNER JOIN user_roles ur ON ur.RoleId = rm.RoleId
                  WHERE ur.UserId = @UserId AND (SELECT MenuOverride FROM users WHERE Id = @UserId) = 0
                  UNION
                  SELECT um.MenuId FROM user_menus um WHERE um.UserId = @UserId
              ) t",
            new { UserId = userId },
            _uow.Transaction);
    }

    public async Task<IEnumerable<long>> GetRoleIdsByUserIdAsync(long userId)
    {
        return await _uow.Connection.QueryAsync<long>(
            "SELECT RoleId FROM user_roles WHERE UserId = @UserId",
            new { UserId = userId },
            _uow.Transaction);
    }

    public async Task SetUserRolesAsync(long userId, IEnumerable<long> roleIds)
    {
        var ids = roleIds?.Distinct().ToArray() ?? Array.Empty<long>();
        await _uow.Connection.ExecuteAsync(
            "DELETE FROM user_roles WHERE UserId = @UserId",
            new { UserId = userId },
            _uow.Transaction);

        foreach (var rid in ids)
        {
            await _uow.Connection.ExecuteAsync(
                "INSERT INTO user_roles (UserId, RoleId) VALUES (@UserId, @RoleId)",
                new { UserId = userId, RoleId = rid },
                _uow.Transaction);
        }
    }

    public async Task SetUserMenusAsync(long userId, IEnumerable<long> menuIds)
    {
        var ids = menuIds?.Distinct().ToArray() ?? Array.Empty<long>();
        await _uow.Connection.ExecuteAsync(
            "DELETE FROM user_menus WHERE UserId = @UserId",
            new { UserId = userId },
            _uow.Transaction);

        foreach (var mid in ids)
        {
            await _uow.Connection.ExecuteAsync(
                "INSERT INTO user_menus (UserId, MenuId) VALUES (@UserId, @MenuId)",
                new { UserId = userId, MenuId = mid },
                _uow.Transaction);
        }
    }

    public async Task SetMenuOverrideAsync(long userId, bool menuOverride)
    {
        await _uow.Connection.ExecuteAsync(
            "UPDATE users SET MenuOverride = @MenuOverride WHERE Id = @UserId",
            new { UserId = userId, MenuOverride = menuOverride },
            _uow.Transaction);
    }

    public async Task<bool> GetMenuOverrideAsync(long userId)
    {
        return await _uow.Connection.ExecuteScalarAsync<bool>(
            "SELECT MenuOverride FROM users WHERE Id = @UserId",
            new { UserId = userId },
            _uow.Transaction);
    }
}
