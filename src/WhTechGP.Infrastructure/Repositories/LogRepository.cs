using Dapper;
using WhTechGP.Core;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Data;

namespace WhTechGP.Infrastructure.Repositories;

/// <summary>
/// 日志查询条件。工业系统排查问题时典型诉求是
///「某台设备、某个时间段、某种级别，消息里含某个单号」——四个维度都要能筛。
/// </summary>
public class LogQuery
{
    /// <summary>级别（Trace/Debug/Info/Warn/Error/Fatal），空表示全部。</summary>
    public IReadOnlyList<string>? Levels { get; set; }

    /// <summary>消息或异常文本关键字。</summary>
    public string? Keyword { get; set; }

    /// <summary>来源（模块/设备/类名）关键字。</summary>
    public string? Source { get; set; }

    public DateTime? From { get; set; }

    public DateTime? To { get; set; }

    /// <summary>分页（第几页、每页几条）。</summary>
    public PagedRequest Page { get; set; } = new();
}

/// <summary>
/// 日志仓储：写入 + 分页多条件查询 + 清理。
/// </summary>
public interface ILogRepository : IRepository<LogEntry>
{
    Task<PagedResult<LogEntry>> QueryAsync(LogQuery query, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LogEntry>> QueryRecentAsync(string? level, int limit, CancellationToken cancellationToken = default);

    Task<int> DeleteOlderThanAsync(DateTime before, CancellationToken cancellationToken = default);

    /// <summary>按级别统计条数（用于统计卡片）。</summary>
    Task<IReadOnlyList<(string Level, long Count)>> CountByLevelAsync(DateTime? from, DateTime? to, CancellationToken cancellationToken = default);

    /// <summary>日志总量与最早时间（容量预估）。</summary>
    Task<(long Total, DateTime? Oldest)> GetStatsAsync(CancellationToken cancellationToken = default);
}

public class LogRepository : Repository<LogEntry>, ILogRepository
{
    public LogRepository(IUnitOfWork uow) : base(uow)
    {
    }

    private string Q(string name) => _uow.Dialect.Quote(name);

    private CommandDefinition Cmd(string sql, object? param, CancellationToken cancellationToken)
        => new(sql, param, _uow.Transaction, cancellationToken: cancellationToken);

    public async Task<PagedResult<LogEntry>> QueryAsync(LogQuery query, CancellationToken cancellationToken = default)
    {
        query ??= new LogQuery();

        var request = query.Page ?? new PagedRequest();
        request.Normalize();

        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        var levels = query.Levels?.Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => l!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray() ?? Array.Empty<string>();

        if (levels.Length > 0)
        {
            conditions.Add($"{Q("Level")} IN @Levels");
            parameters.Add("Levels", levels);
        }

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            conditions.Add($"({Q("Message")} LIKE @Keyword OR {Q("ExceptionText")} LIKE @Keyword OR {Q("UserName")} LIKE @Keyword)");
            parameters.Add("Keyword", $"%{query.Keyword.Trim()}%");
        }

        if (!string.IsNullOrWhiteSpace(query.Source))
        {
            conditions.Add($"{Q("Source")} LIKE @Source");
            parameters.Add("Source", $"%{query.Source.Trim()}%");
        }

        if (query.From is { } from)
        {
            conditions.Add($"{Q("CreatedAt")} >= @From");
            parameters.Add("From", from);
        }

        if (query.To is { } to)
        {
            // 结束时间按「当天 23:59:59」处理更符合直觉
            conditions.Add($"{Q("CreatedAt")} <= @To");
            parameters.Add("To", to.Date.AddDays(1).AddTicks(-1));
        }

        var where = conditions.Count == 0 ? string.Empty : "WHERE " + string.Join(" AND ", conditions);

        var totalRaw = await _uow.Connection.ExecuteScalarAsync<object>(
            Cmd($"SELECT COUNT(1) FROM {Q("logs")} {where}", parameters, cancellationToken));

        var total = totalRaw is null ? 0 : Convert.ToInt64(totalRaw);
        if (total == 0) return PagedResult<LogEntry>.Empty(request.PageIndex, request.PageSize);

        parameters.Add("Offset", request.Offset);
        parameters.Add("Take", request.PageSize);

        // SQL Server 的 OFFSET/FETCH 不支持参数化 OFFSET，这里直接拼数字（已做范围约束，无注入风险）
        var pageSize = request.PageSize;
        var offset = request.Offset;

        var sql = $"SELECT * FROM {Q("logs")} {where} ORDER BY {Q("CreatedAt")} DESC, {Q("Id")} DESC " +
                  _uow.Dialect.LimitOffset(offset, pageSize);

        var rows = await _uow.Connection.QueryAsync<LogEntry>(Cmd(sql, parameters, cancellationToken));

        return PagedResult<LogEntry>.Create(rows, total, request.PageIndex, request.PageSize);
    }

    public async Task<IReadOnlyList<LogEntry>> QueryRecentAsync(
        string? level,
        int limit,
        CancellationToken cancellationToken = default)
    {
        if (limit <= 0) limit = 500;

        var where = string.IsNullOrWhiteSpace(level) ? string.Empty : $"WHERE {Q("Level")} = @Level";

        var sql = _uow.Dialect.Provider == DatabaseProvider.SqlServer
            ? $"SELECT TOP ({limit}) * FROM {Q("logs")} {where} ORDER BY {Q("CreatedAt")} DESC, {Q("Id")} DESC"
            : $"SELECT * FROM {Q("logs")} {where} ORDER BY {Q("CreatedAt")} DESC, {Q("Id")} DESC {_uow.Dialect.Limit(limit)}";

        var rows = await _uow.Connection.QueryAsync<LogEntry>(Cmd(sql, new { Level = level }, cancellationToken));
        return rows.ToList();
    }

    public async Task<int> DeleteOlderThanAsync(DateTime before, CancellationToken cancellationToken = default)
    {
        return await _uow.Connection.ExecuteAsync(
            Cmd($"DELETE FROM {Q("logs")} WHERE {Q("CreatedAt")} < @Before", new { Before = before }, cancellationToken));
    }

    public async Task<IReadOnlyList<(string Level, long Count)>> CountByLevelAsync(
        DateTime? from,
        DateTime? to,
        CancellationToken cancellationToken = default)
    {
        var conditions = new List<string>();
        if (from is { } f) conditions.Add($"{Q("CreatedAt")} >= @From");
        if (to is { } t) conditions.Add($"{Q("CreatedAt")} <= @To");

        var where = conditions.Count == 0 ? string.Empty : "WHERE " + string.Join(" AND ", conditions);

        var sql = $"SELECT {Q("Level")} AS Level, COUNT(1) AS Count FROM {Q("logs")} {where} " +
                  $"GROUP BY {Q("Level")} ORDER BY Count DESC";

        var rows = await _uow.Connection.QueryAsync(Cmd(sql, new { From = from, To = to }, cancellationToken));

        return rows.Select(r => ((string)r.Level, (long)r.Count)).ToList();
    }

    public async Task<(long Total, DateTime? Oldest)> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var totalRaw = await _uow.Connection.ExecuteScalarAsync<object>(
            Cmd($"SELECT COUNT(1) FROM {Q("logs")}", null, cancellationToken));

        var oldestRaw = await _uow.Connection.ExecuteScalarAsync<object>(
            Cmd($"SELECT MIN({Q("CreatedAt")}) FROM {Q("logs")}", null, cancellationToken));

        var total = totalRaw is null ? 0 : Convert.ToInt64(totalRaw);
        var oldest = oldestRaw is null || oldestRaw is DBNull
            ? (DateTime?)null
            : Convert.ToDateTime(oldestRaw);

        return (total, oldest);
    }
}
