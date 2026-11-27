using WhTechGP.Core;
using WhTechGP.Core.Identity;
using WhTechGP.Core.Messaging;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>
/// 告警服务：统一的告警触发 / 确认 / 消除 / 查询。
/// <para>
/// 工业软件的告警必须可确认、可消除、可去重、可追溯；
/// 同时对外广播事件，让界面 badge、声音提示、第三方对接各自响应而无需相互依赖。
/// </para>
/// </summary>
public interface IAlarmService
{
    /// <summary>触发告警（同码未消除则累加次数）。</summary>
    Task<long> RaiseAsync(string code, string source, string level, string message, string? data = null);

    Task<long> RaiseAsync(string code, string source, Exception exception, string? data = null);

    Task<bool> AcknowledgeAsync(long id, string? user = null);

    /// <summary>按告警码消除（设备恢复时调用）。</summary>
    Task<int> ClearAsync(string code);

    /// <summary>消除某个来源的全部告警（设备离线恢复、模块卸载）。</summary>
    Task<int> ClearBySourceAsync(string source);

    Task<IReadOnlyList<AlarmEntry>> QueryAsync(string? level = null, string? state = null, int limit = 200);

    Task<long> CountActiveAsync();

    /// <summary>活跃告警数变化事件（UI 红点提示）。</summary>
    event EventHandler<long>? ActiveCountChanged;
}

public sealed class AlarmService : IAlarmService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IEventBus _eventBus;
    private readonly ILogger<AlarmService> _logger;
    private readonly ICurrentUserContext _currentUser;
    private long _lastActiveCount = -1;

    public AlarmService(
        IServiceScopeFactory scopeFactory,
        IEventBus eventBus,
        ICurrentUserContext currentUser,
        ILogger<AlarmService> logger)
    {
        _scopeFactory = scopeFactory;
        _eventBus = eventBus;
        _currentUser = currentUser;
        _logger = logger;
    }

    public event EventHandler<long>? ActiveCountChanged;

    public async Task<long> RaiseAsync(string code, string source, string level, string message, string? data = null)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();

            var id = await repo.RaiseAlarmAsync(new AlarmEntry
            {
                Code = code,
                Source = source,
                Level = level,
                Message = message,
                Data = data,
                OccurredAt = DateTime.Now,
            });

            _eventBus.Publish(new AlarmRaisedNotification(code, source, level, message, id));
            _logger.LogWarning("告警触发：[{Level}] {Source}/{Code} - {Message}", level, source, code, message);

            _ = NotifyActiveCountChangedAsync();
            return id;
        }
        catch (Exception ex)
        {
            // 告警写入失败不能反过来影响业务主流程
            _logger.LogError(ex, "写入告警失败：{Code}", code);
            return 0;
        }
    }

    public Task<long> RaiseAsync(string code, string source, Exception exception, string? data = null)
        => RaiseAsync(code, source, "Error", exception.Message, data ?? exception.ToString());

    public async Task<bool> AcknowledgeAsync(long id, string? user = null)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();

            var result = await repo.AcknowledgeAlarmAsync(id, user ?? _currentUser.UserName ?? "SYSTEM");
            if (result) _ = NotifyActiveCountChangedAsync();

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "确认告警失败：{Id}", id);
            return false;
        }
    }

    public async Task<int> ClearAsync(string code)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();

            var count = await repo.ClearAlarmsAsync(code, null);
            if (count > 0)
            {
                _eventBus.Publish(new AlarmClearedNotification(code, count));
                _ = NotifyActiveCountChangedAsync();
            }

            return count;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "消除告警失败：{Code}", code);
            return 0;
        }
    }

    public async Task<int> ClearBySourceAsync(string source)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();

        var count = await repo.ClearAlarmsAsync(null, source);
        if (count > 0) _ = NotifyActiveCountChangedAsync();

        return count;
    }

    public async Task<IReadOnlyList<AlarmEntry>> QueryAsync(string? level = null, string? state = null, int limit = 200)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();
        return await repo.QueryAlarmsAsync(level, state, limit);
    }

    public async Task<long> CountActiveAsync()
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();
            return await repo.CountActiveAlarmsAsync();
        }
        catch
        {
            return 0;
        }
    }

    private async Task NotifyActiveCountChangedAsync()
    {
        var count = await CountActiveAsync();
        if (count == _lastActiveCount) return;

        _lastActiveCount = count;
        ActiveCountChanged?.Invoke(this, count);
    }
}

/// <summary>告警触发通知（事件总线消息）。</summary>
public sealed record AlarmRaisedNotification(string Code, string Source, string Level, string Message, long Id);

/// <summary>告警消除通知。</summary>
public sealed record AlarmClearedNotification(string Code, int Count);
