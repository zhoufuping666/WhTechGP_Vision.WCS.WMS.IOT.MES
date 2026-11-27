using WhTechGP.Core;
using WhTechGP.Core.Identity;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>
/// 运行时配置服务：appsettings.json（静态） + 数据库 settings 表（可运行时修改，优先级更高）。
/// <para>
/// 现场调试时改一个心跳周期就要改配置文件、重启程序是无法接受的；
/// 让配置走库并带缓存，既能在界面上直接改，又不牺牲读取性能。
/// </para>
/// </summary>
public interface ISettingService
{
    Task<string?> GetAsync(string key, string? defaultValue = null, string category = "General", CancellationToken cancellationToken = default);

    Task<T> GetAsync<T>(string key, T defaultValue, string category = "General", CancellationToken cancellationToken = default);

    Task SetAsync(string key, string? value, string category = "General", string? description = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SystemSetting>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<Result> SaveAsync(SystemSetting setting, CancellationToken cancellationToken = default);

    /// <summary>清空缓存（多客户端/多进程场景在外部改库后调用）。</summary>
    void Invalidate();
}

public sealed class SettingService : ISettingService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly IMemoryCacheService _cache;
    private readonly ICurrentUserContext _currentUser;
    private readonly ILogger<SettingService> _logger;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public SettingService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        IMemoryCacheService cache,
        ICurrentUserContext currentUser,
        ILogger<SettingService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _cache = cache;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<string?> GetAsync(string key, string? defaultValue = null, string category = "General", CancellationToken cancellationToken = default)
    {
        var cacheKey = $"setting:{category}:{key}";

        var cached = await _cache.GetOrCreateAsync(cacheKey, async () =>
            await LoadAsync(category, key).ConfigureAwait(false), slidingExpiration: CacheDuration);

        // 库中存在则以库为准，否则回退配置文件，最后回退默认值
        return cached ?? _configuration[$"App:{key}"] ?? defaultValue;
    }

    public async Task<T> GetAsync<T>(string key, T defaultValue, string category = "General", CancellationToken cancellationToken = default)
    {
        var raw = await GetAsync(key, category: category, cancellationToken: cancellationToken);
        if (raw is null) return defaultValue;

        try
        {
            var targetType = typeof(T);
            var underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;

            if (underlying == typeof(bool))
                return (T)(object)(raw.Equals("1") || raw.Equals("true", StringComparison.OrdinalIgnoreCase));

            if (underlying.IsEnum)
                return (T)Enum.Parse(underlying, raw, true);

            return (T)Convert.ChangeType(raw, underlying);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "配置项 {Category}.{Key} 类型转换失败，使用默认值", category, key);
            return defaultValue;
        }
    }

    public async Task SetAsync(string key, string? value, string category = "General", string? description = null, CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();

        var setting = await repo.GetSettingAsync(category, key) ?? new SystemSetting
        {
            Category = category,
            Key = key,
            DefaultValue = value,
        };

        setting.Value = value;
        if (description is not null) setting.Description = description;
        setting.UpdatedAt = DateTime.Now;
        setting.UpdatedBy = _currentUser.UserName;

        await repo.SaveSettingAsync(setting);
        _cache.Remove($"setting:{category}:{key}");
    }

    public async Task<IReadOnlyList<SystemSetting>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();
        return await repo.GetSettingsAsync(cancellationToken);
    }

    public async Task<Result> SaveAsync(SystemSetting setting, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(setting.Key))
            return Result.Failure("配置键不能为空。", ErrorCodes.Validation);

        if (!setting.IsEditable)
            return Result.Failure($"配置项 {setting.Key} 不允许修改。", ErrorCodes.Forbidden);

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();

            setting.UpdatedAt = DateTime.Now;
            setting.UpdatedBy = _currentUser.UserName ?? setting.UpdatedBy;

            var ok = await repo.SaveSettingAsync(setting);
            _cache.Remove($"setting:{setting.Category}:{setting.Key}");

            return ok ? Result.Success("配置已保存") : Result.Failure("配置保存失败。");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "保存配置失败：{Key}", setting.Key);
            return Result.Failure($"保存配置失败：{ex.Message}", exception: ex);
        }
    }

    public void Invalidate() => _cache.RemoveByPrefix("setting:");

    private async Task<string?> LoadAsync(string category, string key)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();
            return await repo.GetSettingValueAsync(category, key);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "读取数据库配置失败（将使用配置文件默认值）：{Key}", key);
            return null;
        }
    }
}
