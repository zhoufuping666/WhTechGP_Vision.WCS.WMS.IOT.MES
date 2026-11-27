using System.Security.Cryptography;
using System.Text;
using WhTechGP.Application.Models;
using WhTechGP.Core;
using WhTechGP.Core.Identity;
using WhTechGP.Domain.Common;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>
/// 认证服务：登录验证、权限加载与登录审计。
/// </summary>
public interface IAuthService
{
    SessionContext Session { get; }

    /// <summary>校验用户名密码，成功后加载角色与操作权限到会话。</summary>
    Task<OperationResult<User>> LoginAsync(string userName, string password);

    void Logout();
}

/// <summary>
/// 密码哈希器（PBKDF2-SHA256，100000 次迭代 + 随机盐）。
/// <para>
/// 旧系统使用无盐 MD5，彩虹表可在秒级反查；工业软件涉及生产参数与库存数据，
/// 密码强度是合规底线。此处保留对旧 MD5 口令的兼容：登录成功时自动升级为 PBKDF2。
/// </para>
/// </summary>
public static class PasswordHasher
{
    private const int Iterations = 100_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const string Prefix = "pbkdf2";

    /// <summary>生成 PBKDF2 口令散列，格式：<c>pbkdf2$iterations$saltBase64$hashBase64</c>。</summary>
    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, HashSize);

        return $"{Prefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    /// <summary>校验口令，兼容旧的 32 位 MD5 散列。</summary>
    public static bool Verify(string password, string? storedHash, out bool needsUpgrade)
    {
        needsUpgrade = false;

        if (string.IsNullOrWhiteSpace(storedHash)) return false;

        // 兼容旧口令：32 位十六进制 MD5
        if (storedHash.Length == 32 && !storedHash.Contains('$'))
        {
            var legacy = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(password))).ToLowerInvariant();
            if (!string.Equals(legacy, storedHash, StringComparison.Ordinal)) return false;

            needsUpgrade = true;
            return true;
        }

        var parts = storedHash.Split('$');
        if (parts.Length != 4 || parts[0] != Prefix) return false;
        if (!int.TryParse(parts[1], out var iterations)) return false;

        var salt = Convert.FromBase64String(parts[2]);
        var expected = Convert.FromBase64String(parts[3]);

        var actual = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, expected.Length);

        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    /// <summary>是否为旧版 MD5 散列（用于后台批量升级提示）。</summary>
    public static bool IsLegacyHash(string? storedHash)
        => !string.IsNullOrWhiteSpace(storedHash) && storedHash.Length == 32 && !storedHash!.Contains('$');
}

public class AuthService : IAuthService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IPermissionService _permissionService;
    private readonly IAuditService _auditService;
    private readonly ILogger<AuthService>? _logger;

    /// <summary>
    /// 会话由容器托管为单例：登录态是全局共享状态，且 CurrentUserContext / 仓储审计字段
    /// 都需要读它。若由 AuthService 自己 new，会形成
    /// AuthService → IAuditService → ICurrentUserContext → AuthService 的循环依赖。
    /// </summary>
    public AuthService(
        IServiceScopeFactory scopeFactory,
        IPermissionService permissionService,
        IAuditService auditService,
        SessionContext session,
        ILogger<AuthService>? logger = null)
    {
        _scopeFactory = scopeFactory;
        _permissionService = permissionService;
        _auditService = auditService;
        Session = session;
        _logger = logger;
    }

    public SessionContext Session { get; }

    public async Task<OperationResult<User>> LoginAsync(string userName, string password)
    {
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
            return OperationResult.Fail<User>("用户名或密码不能为空");

        using var scope = _scopeFactory.CreateScope();
        var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        var user = await userRepository.GetByUserNameAsync(userName.Trim());
        if (user is null)
            return OperationResult.Fail<User>("用户名或密码错误");

        if (!user.IsEnabled)
            return OperationResult.Fail<User>("该账号已被禁用");

        if (!PasswordHasher.Verify(password, user.PasswordHash, out var needsUpgrade))
            return OperationResult.Fail<User>("用户名或密码错误");

        // 旧 MD5 口令登录成功后立即升级，无需用户配合改密码
        if (needsUpgrade)
        {
            user.PasswordHash = PasswordHasher.Hash(password);
            await userRepository.UpdateAsync(user);
            _logger?.LogInformation("已自动升级用户 {UserName} 的口令散列", user.UserName);
        }

        var roles = (await userRepository.GetRolesAsync(user.Id)).ToList();

        Session.CurrentUser = user;
        Session.Roles = roles;

        await _permissionService.LoadAsync(user.Id, roles.Select(r => r.Id), Session.IsAdmin);

        await _auditService.LogAsync("Login", "users", user.Id.ToString(), $"用户 {user.UserName} 登录成功");

        return OperationResult.Ok(user);
    }

    public void Logout()
    {
        var userName = Session.CurrentUser?.UserName;
        var userId = Session.CurrentUser?.Id;

        if (!string.IsNullOrEmpty(userName))
            _ = _auditService.LogAsync("Logout", "users", userId?.ToString(), $"用户 {userName} 退出登录");

        Session.Clear();
        _permissionService.Clear();
    }

    /// <summary>生成口令散列（新增用户时使用）。</summary>
    public static string HashPassword(string password) => PasswordHasher.Hash(password);
}
