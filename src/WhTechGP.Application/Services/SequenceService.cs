using WhTechGP.Core;
using WhTechGP.Core.Identity;
using WhTechGP.Core.Id;
using WhTechGP.Core.Threading;

// 为避免与 WhTechGP.Domain.Entities.AuditLog 的命名歧义，类型别名统一在文件头声明
using AuditLogEntity = WhTechGP.Domain.Entities.AuditLog;
using WhTechGP.Infrastructure.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>
/// 单据号/流水号服务。MES 的工单号、WMS 的入库单号、WCS 的任务号都依赖它。
/// 要求：全局唯一、按天重置可选、并发安全、可读。
/// </summary>
public interface ISequenceService
{
    /// <summary>取下一个流水号（数值）。</summary>
    Task<long> NextValueAsync(string key, DateTime? businessDate = null, int step = 1, CancellationToken cancellationToken = default);

    /// <summary>生成完整单据号，如 MO2026091800001。</summary>
    Task<string> NextNumberAsync(string prefix, DateTime? businessDate = null, int width = 5, CancellationToken cancellationToken = default);

    /// <summary>生成雪花 ID（客户端生成主键，避免依赖数据库自增）。</summary>
    long NextId();
}

public sealed class SequenceService : ISequenceService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SequenceService> _logger;
    private readonly SnowflakeIdGenerator _idGenerator;
    private readonly Dictionary<string, AsyncLock> _locks = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _sync = new();

    public SequenceService(IServiceScopeFactory scopeFactory, ILogger<SequenceService> logger, SnowflakeIdGenerator? idGenerator = null)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _idGenerator = idGenerator ?? new SnowflakeIdGenerator(1);
    }

    public async Task<long> NextValueAsync(string key, DateTime? businessDate = null, int step = 1, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("序列键不能为空。", nameof(key));

        var date = (businessDate ?? DateTime.Now).Date;
        var keyLock = GetLock(key);

        using (await keyLock.LockAsync(cancellationToken).ConfigureAwait(false))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var repo = scope.ServiceProvider.GetRequiredService<ISequenceStore>();
                return await repo.NextAsync(key, date, step, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "获取流水号失败：{Key}", key);
                throw;
            }
        }
    }

    public async Task<string> NextNumberAsync(string prefix, DateTime? businessDate = null, int width = 5, CancellationToken cancellationToken = default)
    {
        var date = businessDate ?? DateTime.Now;
        var value = await NextValueAsync(prefix, date, 1, cancellationToken).ConfigureAwait(false);
        return DocumentNumber.Generate(prefix, value, date, width);
    }

    public long NextId() => _idGenerator.NextId();

    private AsyncLock GetLock(string key)
    {
        lock (_sync)
        {
            if (!_locks.TryGetValue(key, out var value))
                _locks[key] = value = new AsyncLock();

            return value;
        }
    }
}

/// <summary><see cref="ISequenceStore"/> 的仓储实现（基于 sequences 表）。</summary>
public sealed class SequenceStore : ISequenceStore
{
    private readonly IPlatformRepository _repository;

    public SequenceStore(IPlatformRepository repository) => _repository = repository;

    public Task<long> NextAsync(string key, DateTime businessDate, int step = 1, CancellationToken cancellationToken = default)
        => _repository.NextSequenceAsync(key, businessDate, step, cancellationToken);
}

/// <summary>
/// 审计服务：记录关键业务操作（谁、何时、对什么、从什么改成什么）。
/// 写入失败不影响主流程（审计是旁路能力）。
/// </summary>
public interface IAuditService
{
    Task LogAsync(string action, string? entityName = null, string? entityId = null, string? description = null,
        string? oldValue = null, string? newValue = null, CancellationToken cancellationToken = default);

    Task<PagedResult<AuditLogEntity>> QueryAsync(PagedRequest request, string? action = null, string? keyword = null,
        CancellationToken cancellationToken = default);
}

public sealed class AuditService : IAuditService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ICurrentUserContext _currentUser;
    private readonly ILogger<AuditService> _logger;

    public AuditService(IServiceScopeFactory scopeFactory, ICurrentUserContext currentUser, ILogger<AuditService> logger)
    {
        _scopeFactory = scopeFactory;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task LogAsync(string action, string? entityName = null, string? entityId = null, string? description = null,
        string? oldValue = null, string? newValue = null, CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();

            await repo.InsertAuditAsync(new AuditLogEntity
            {
                UserId = _currentUser.UserId,
                UserName = _currentUser.UserName,
                Action = action,
                EntityName = entityName,
                EntityId = entityId,
                Description = description,
                OldValue = oldValue,
                NewValue = newValue,
                CreatedAt = DateTime.Now,
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "写入审计日志失败：{Action}", action);
        }
    }

    public async Task<PagedResult<AuditLogEntity>> QueryAsync(PagedRequest request, string? action = null, string? keyword = null,
        CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();
        return await repo.QueryAuditAsync(request, action, keyword, cancellationToken);
    }
}
