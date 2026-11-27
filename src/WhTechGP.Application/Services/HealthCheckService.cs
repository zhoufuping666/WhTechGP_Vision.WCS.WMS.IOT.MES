using Dapper;
using WhTechGP.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>单项健康检查结果。</summary>
public sealed class HealthCheckResult
{
    public required string Name { get; init; }

    public bool Healthy { get; init; }

    public string Message { get; init; } = string.Empty;

    public TimeSpan Duration { get; init; }

    public Exception? Error { get; init; }

    public DateTime CheckedAt { get; init; } = DateTime.Now;
}

/// <summary>
/// 健康检查服务：数据库、设备通道、外部接口的可用性探测。
/// 长期运行的系统必须能自检并在界面上给出「数据库正常 / PLC 离线」这类明确指示，
/// 而不是等到用户发现数据不对才排查。
/// </summary>
public interface IHealthCheckService
{
    IReadOnlyList<HealthCheckResult> LastResults { get; }

    /// <summary>整体是否健康。</summary>
    bool IsHealthy { get; }

    /// <summary>注册自定义检查项（插件可注册自己设备的检查）。</summary>
    void Register(string name, Func<IServiceProvider, CancellationToken, Task<(bool Healthy, string Message)>> check);

    void Unregister(string name);

    Task<IReadOnlyList<HealthCheckResult>> CheckAllAsync(CancellationToken cancellationToken = default);

    Task<HealthCheckResult> CheckAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>数据库连通性快速探测（供启动自检与状态栏轮询）。</summary>
    Task<bool> CheckDatabaseAsync(CancellationToken cancellationToken = default);

    event EventHandler<IReadOnlyList<HealthCheckResult>>? Checked;
}

public sealed class HealthCheckService : IHealthCheckService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<HealthCheckService> _logger;
    private readonly Dictionary<string, Func<IServiceProvider, CancellationToken, Task<(bool, string)>>> _checks = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _sync = new();
    private List<HealthCheckResult> _lastResults = new();

    public HealthCheckService(IServiceProvider serviceProvider, ILogger<HealthCheckService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        RegisterDefaultChecks();
    }

    public IReadOnlyList<HealthCheckResult> LastResults
    {
        get
        {
            lock (_sync) return _lastResults.ToList();
        }
    }

    public bool IsHealthy
    {
        get
        {
            lock (_sync) return _lastResults.Count == 0 || _lastResults.All(r => r.Healthy);
        }
    }

    public event EventHandler<IReadOnlyList<HealthCheckResult>>? Checked;

    private void RegisterDefaultChecks()
    {
        Register("Database", async (sp, ct) =>
        {
            using var scope = sp.CreateScope();
            var uow = scope.ServiceProvider.GetRequiredService<WhTechGP.Infrastructure.Data.IUnitOfWork>();

            var value = await uow.Connection.ExecuteScalarAsync<object>(
                new CommandDefinition("SELECT 1", transaction: uow.Transaction, cancellationToken: ct));
            return (value is not null, value is not null ? "数据库连接正常" : "数据库无响应");
        });
    }

    public void Register(string name, Func<IServiceProvider, CancellationToken, Task<(bool Healthy, string Message)>> check)
    {
        lock (_sync) _checks[name] = check;
    }

    public void Unregister(string name)
    {
        lock (_sync) _checks.Remove(name);
    }

    public async Task<IReadOnlyList<HealthCheckResult>> CheckAllAsync(CancellationToken cancellationToken = default)
    {
        List<KeyValuePair<string, Func<IServiceProvider, CancellationToken, Task<(bool, string)>>>> snapshot;

        lock (_sync)
            snapshot = _checks.ToList();

        var results = new List<HealthCheckResult>(snapshot.Count);

        foreach (var item in snapshot)
            results.Add(await RunAsync(item.Key, item.Value, cancellationToken).ConfigureAwait(false));

        lock (_sync)
            _lastResults = results;

        Checked?.Invoke(this, results);
        return results;
    }

    public async Task<HealthCheckResult> CheckAsync(string name, CancellationToken cancellationToken = default)
    {
        Func<IServiceProvider, CancellationToken, Task<(bool, string)>>? check;

        lock (_sync)
            _checks.TryGetValue(name, out check);

        if (check is null)
            return new HealthCheckResult { Name = name, Healthy = false, Message = "未注册的检查项" };

        return await RunAsync(name, check, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> CheckDatabaseAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await CheckAsync("Database", cancellationToken).ConfigureAwait(false);
            return result.Healthy;
        }
        catch
        {
            return false;
        }
    }

    private async Task<HealthCheckResult> RunAsync(
        string name,
        Func<IServiceProvider, CancellationToken, Task<(bool Healthy, string Message)>> check,
        CancellationToken cancellationToken)
    {
        var startedAt = DateTime.Now;

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var (healthy, message) = await check(scope.ServiceProvider, cancellationToken).ConfigureAwait(false);

            return new HealthCheckResult
            {
                Name = name,
                Healthy = healthy,
                Message = message,
                Duration = DateTime.Now - startedAt,
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "健康检查失败：{Name}", name);

            return new HealthCheckResult
            {
                Name = name,
                Healthy = false,
                Message = ex.Message,
                Duration = DateTime.Now - startedAt,
                Error = ex,
            };
        }
    }
}
