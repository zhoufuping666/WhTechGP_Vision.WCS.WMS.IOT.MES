using WhTechGP.Core;
using WhTechGP.Core.Identity;
using WhTechGP.Core.Messaging;
using WhTechGP.Infrastructure.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>
/// 操作级权限服务（按钮 / 接口级权限码）。
/// <para>
/// 菜单权限只解决「能不能进页面」，工业软件还需要控制
/// 「能不能强制完成任务」「能不能修改已审核单据」这类高风险操作。
/// 权限码形如 <c>wcs.task.forceComplete</c>，支持 <c>wcs.*</c> 通配与 <c>*</c> 超级权限。
/// </para>
/// </summary>
public interface IPermissionService
{
    /// <summary>当前用户是否拥有指定权限。</summary>
    bool HasPermission(string permissionCode);

    /// <summary>当前用户是否拥有任一权限。</summary>
    bool HasAnyPermission(params string[] permissionCodes);

    /// <summary>当前用户是否拥有全部权限。</summary>
    bool HasAllPermissions(params string[] permissionCodes);

    /// <summary>当前用户全部权限码（诊断用）。</summary>
    IReadOnlyList<string> CurrentPermissions { get; }

    /// <summary>登录成功后加载权限（清空缓存）。</summary>
    Task LoadAsync(long userId, IEnumerable<long> roleIds, bool isAdmin, CancellationToken cancellationToken = default);

    /// <summary>登出时清空。</summary>
    void Clear();
}

public sealed class PermissionService : IPermissionService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IMemoryCacheService _cache;
    private readonly IEventBus _eventBus;
    private readonly ILogger<PermissionService> _logger;
    private readonly object _sync = new();
    private List<string> _permissions = new();
    private bool _isAdmin;
    private long _userId;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    public PermissionService(
        IServiceScopeFactory scopeFactory,
        IMemoryCacheService cache,
        IEventBus eventBus,
        ILogger<PermissionService> logger)
    {
        _scopeFactory = scopeFactory;
        _cache = cache;
        _eventBus = eventBus;
        _logger = logger;
    }

    public IReadOnlyList<string> CurrentPermissions
    {
        get
        {
            lock (_sync) return _permissions.ToList();
        }
    }

    public bool HasPermission(string permissionCode)
    {
        if (string.IsNullOrWhiteSpace(permissionCode)) return true;

        lock (_sync)
        {
            if (_isAdmin) return true;
        }

        List<string> snapshot;
        lock (_sync)
            snapshot = _permissions;

        if (snapshot.Count == 0) return false;
        if (snapshot.Contains("*")) return true;
        if (snapshot.Contains(permissionCode, StringComparer.OrdinalIgnoreCase)) return true;

        // 通配：wcs.* 匹配 wcs.task.forceComplete
        foreach (var granted in snapshot)
        {
            if (!granted.EndsWith(".*", StringComparison.Ordinal)) continue;

            var prefix = granted[..^1];
            if (permissionCode.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
        }

        return false;
    }

    public bool HasAnyPermission(params string[] permissionCodes)
        => permissionCodes.Length == 0 || permissionCodes.Any(HasPermission);

    public bool HasAllPermissions(params string[] permissionCodes)
        => permissionCodes.All(HasPermission);

    public async Task LoadAsync(long userId, IEnumerable<long> roleIds, bool isAdmin, CancellationToken cancellationToken = default)
    {
        var roles = roleIds?.Distinct().ToList() ?? new List<long>();

        try
        {
            var cacheKey = $"permissions:user:{userId}";
            var permissions = await _cache.GetOrCreateAsync(cacheKey, async () =>
            {
                using var scope = _scopeFactory.CreateScope();
                var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();

                try
                {
                    return (await repo.GetPermissionsAsync(roles)).ToList();
                }
                catch (Exception ex)
                {
                    // role_permissions 表缺失时不应阻断登录
                    _logger.LogDebug(ex, "读取权限失败（可能尚未初始化权限表）");
                    return new List<string>();
                }
            }, slidingExpiration: CacheDuration);

            lock (_sync)
            {
                _userId = userId;
                _isAdmin = isAdmin;
                _permissions = permissions ?? new List<string>();
            }

            _eventBus.Publish(new PermissionsLoadedNotification(userId, _permissions.Count));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "加载用户权限失败：{UserId}", userId);

            lock (_sync)
            {
                _userId = userId;
                _isAdmin = isAdmin;
                _permissions = new List<string>();
            }
        }
    }

    public void Clear()
    {
        long userId;
        lock (_sync)
        {
            userId = _userId;
            _userId = 0;
            _isAdmin = false;
            _permissions = new List<string>();
        }

        // 必须在置零之前取出 userId，否则清理的是 permissions:user:0，旧缓存残留
        if (userId > 0)
            _cache.Remove($"permissions:user:{userId}");
    }
}

/// <summary>权限加载完成通知。</summary>
public sealed record PermissionsLoadedNotification(long UserId, int PermissionCount);

/// <summary>
/// 当前用户上下文：把登录会话、权限、租户暴露给内核与各层（仓储审计字段依赖它）。
/// </summary>
public sealed class CurrentUserContext : ICurrentUserContext
{
    private readonly Models.SessionContext _session;
    private readonly IPermissionService _permissionService;

    /// <summary>
    /// 只依赖会话快照与权限服务，不反向依赖 IAuthService——
    /// 否则会与「AuthService → IAuditService → ICurrentUserContext」构成 DI 循环。
    /// </summary>
    public CurrentUserContext(Models.SessionContext session, IPermissionService permissionService)
    {
        _session = session;
        _permissionService = permissionService;
    }

    public long? UserId => _session.CurrentUser?.Id;

    public string? UserName => _session.CurrentUser?.UserName;

    public string? TenantId => null;

    public bool HasPermission(string permissionCode) => _permissionService.HasPermission(permissionCode);
}

/// <summary>
/// 通知服务：统一的消息中心（信息/成功/警告/错误）。
/// 业务代码不需要知道 UI 是否存在，界面订阅事件总线即可展示 Snackbar / 状态栏提示。
/// </summary>
public enum NotificationLevel
{
    Info = 0,
    Success = 1,
    Warning = 2,
    Error = 3,
}

public sealed record NotificationItem(NotificationLevel Level, string Message, string? Source = null, DateTime CreatedAt = default);

public interface INotificationService
{
    void Info(string message, string? source = null);

    void Success(string message, string? source = null);

    void Warning(string message, string? source = null);

    void Error(string message, string? source = null);

    IReadOnlyList<NotificationItem> Recent { get; }

    void Clear();

    event EventHandler<NotificationItem>? Published;
}

public sealed class NotificationService : INotificationService
{
    private readonly IEventBus _eventBus;
    private readonly ILogger<NotificationService> _logger;
    private readonly List<NotificationItem> _recent = new();
    private readonly object _sync = new();
    private const int MaxRecent = 200;

    public NotificationService(IEventBus eventBus, ILogger<NotificationService> logger)
    {
        _eventBus = eventBus;
        _logger = logger;
    }

    public IReadOnlyList<NotificationItem> Recent
    {
        get
        {
            lock (_sync) return _recent.ToList();
        }
    }

    public event EventHandler<NotificationItem>? Published;

    public void Info(string message, string? source = null) => Publish(NotificationLevel.Info, message, source);

    public void Success(string message, string? source = null) => Publish(NotificationLevel.Success, message, source);

    public void Warning(string message, string? source = null) => Publish(NotificationLevel.Warning, message, source);

    public void Error(string message, string? source = null) => Publish(NotificationLevel.Error, message, source);

    public void Clear()
    {
        lock (_sync) _recent.Clear();
    }

    private void Publish(NotificationLevel level, string message, string? source)
    {
        var item = new NotificationItem(level, message, source, DateTime.Now);

        lock (_sync)
        {
            _recent.Add(item);
            if (_recent.Count > MaxRecent) _recent.RemoveAt(0);
        }

        switch (level)
        {
            case NotificationLevel.Error:
                _logger.LogError("[通知] {Source} {Message}", source, message);
                break;
            case NotificationLevel.Warning:
                _logger.LogWarning("[通知] {Source} {Message}", source, message);
                break;
            default:
                _logger.LogInformation("[通知] {Source} {Message}", source, message);
                break;
        }

        try
        {
            Published?.Invoke(this, item);
            _eventBus.Publish(item);
        }
        catch
        {
            // UI 未就绪时忽略
        }
    }
}
