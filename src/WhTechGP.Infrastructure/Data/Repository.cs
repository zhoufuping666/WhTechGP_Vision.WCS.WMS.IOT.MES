using System.Data;
using System.Data.Common;
using System.Reflection;
using Dapper;
using WhTechGP.Core;
using WhTechGP.Core.Identity;
using WhTechGP.Domain.Common;

namespace WhTechGP.Infrastructure.Data;

/// <summary>
/// 通用仓储接口。相比旧版新增：CancellationToken、分页、软删除、批量插入、
/// 审计字段自动填充、乐观并发，且全部 SQL 由 <see cref="ISqlDialect"/> 生成（跨数据库可用）。
/// </summary>
public interface IRepository<T> where T : class
{
    /// <summary>表名（由 <see cref="TableAttribute"/> 或类名推断）。</summary>
    string TableName { get; }

    Task<T?> GetByIdAsync(object id, CancellationToken cancellationToken = default);
    Task<IEnumerable<T>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<T>> QueryAsync(string sql, object? param = null, CancellationToken cancellationToken = default);
    Task<T?> QueryFirstOrDefaultAsync(string sql, object? param = null, CancellationToken cancellationToken = default);
    Task<TResult?> QueryScalarAsync<TResult>(string sql, object? param = null, CancellationToken cancellationToken = default);

    Task<long> InsertAsync(T entity, CancellationToken cancellationToken = default);
    Task<int> InsertManyAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(T entity, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(object id, CancellationToken cancellationToken = default);
    Task<int> DeleteManyAsync(string where, object? param = null, CancellationToken cancellationToken = default);
    Task<int> ExecuteAsync(string sql, object? param = null, CancellationToken cancellationToken = default);

    Task<long> CountAsync(string? where = null, object? param = null, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(string where, object? param = null, CancellationToken cancellationToken = default);

    /// <summary>服务端分页查询（大数据量列表页必须使用，禁止全表加载）。</summary>
    Task<PagedResult<T>> PagedAsync(
        PagedRequest request,
        string? where = null,
        object? param = null,
        string? orderBy = null,
        CancellationToken cancellationToken = default);
}

public class Repository<T> : IRepository<T> where T : class
{
    protected readonly IUnitOfWork _uow;
    private readonly ICurrentUserContext? _currentUser;
    private static readonly PropertyInfo[] CachedProperties = GetInsertableProperties();
    private static readonly string? CachedTableName = ResolveTableName();
    private static readonly PropertyInfo? KeyProperty = ResolveKeyProperty();
    private static readonly PropertyInfo? VersionProperty = ResolveVersionProperty();
    private static readonly bool IsSoftDeletable = typeof(ISoftDelete).IsAssignableFrom(typeof(T));
    private static readonly bool HasAudit = typeof(IHasAudit).IsAssignableFrom(typeof(T));

    public Repository(IUnitOfWork uow, ICurrentUserContext? currentUser = null)
    {
        _uow = uow;
        _currentUser = currentUser;
    }

    protected ISqlDialect Dialect => _uow.Dialect;

    public string TableName => CachedTableName ?? typeof(T).Name;

    private string Quoted => Dialect.Quote(TableName);

    private string KeyColumnName => KeyProperty?.Name ?? "Id";

    /// <summary>
    /// 把 Dapper 调用统一封装为带 <see cref="CancellationToken"/> 的 <see cref="CommandDefinition"/>。
    /// 旧实现虽然方法签名收了 token 却从不传给 Dapper，导致「取消」形同虚设——
    /// 数据库慢查询 / 设备离线时无法真正中断，长期运行会堆积未完成请求。
    /// </summary>
    private CommandDefinition Command(string sql, object? param, CancellationToken cancellationToken)
        => new(sql, param, _uow.Transaction, cancellationToken: cancellationToken);

    #region 查询

    /// <summary>
    /// 在一条「本次查询专用」的连接上执行读操作。
    /// <para>
    /// 桌面端 UoW 实际是单例（Scoped 在无请求边界时等价于单例），若所有页面共用一条连接，
    /// MySQL 会因「同一连接上存在未读完的 DataReader」而拒绝并发查询，
    /// 表现为切页 / 连点刷新时表格空白。这里统一走 <see cref="IUnitOfWork.AcquireReadConnection"/>：
    /// 有事务时复用事务连接，否则用独立短连接，用完立即归还连接池。
    /// </para>
    /// </summary>
    private async Task<TResult> ReadAsync<TResult>(
        Func<DbConnection, DbTransaction?, Task<TResult>> action,
        CancellationToken cancellationToken)
    {
        var (connection, owns) = _uow.AcquireReadConnection();

        try
        {
            var dbConnection = connection as DbConnection;
            var dbTransaction = owns ? null : _uow.Transaction as DbTransaction;

            if (dbConnection is null)
            {
                // 理论上不会发生（工厂统一返回 DbConnection）；保底走原路径
                return await action(null!, dbTransaction).ConfigureAwait(false);
            }

            return await action(dbConnection, dbTransaction).ConfigureAwait(false);
        }
        finally
        {
            if (owns) SafeDispose(connection);
        }
    }

    private static void SafeDispose(IDbConnection connection)
    {
        try
        {
            connection.Dispose();
        }
        catch
        {
            // 归还连接池失败不应影响读取结果
        }
    }

    /// <summary>构造不带事务的 CommandDefinition（连接由调用方提供时使用）。</summary>
    private static CommandDefinition CommandNoTx(string sql, object? param, CancellationToken cancellationToken)
        => new(sql, param, cancellationToken: cancellationToken);

    public async Task<T?> GetByIdAsync(object id, CancellationToken cancellationToken = default)
        => await ReadAsync(async (connection, transaction) =>
        {
            // 注意：传给 BuildSelect 的是「条件表达式」而非完整子句，
            // 不要再带 WHERE 前缀——BuildSelect 内部会统一拼接，否则会生成 "WHERE WHERE ..."
            var sql = BuildSelect($"{Dialect.Quote(KeyColumnName)} = @Id {Dialect.Limit(1)}");
            return await connection.QueryFirstOrDefaultAsync<T>(
                new CommandDefinition(sql, new { Id = id }, transaction, cancellationToken: cancellationToken))
                .ConfigureAwait(false);
        }, cancellationToken).ConfigureAwait(false);

    public async Task<IEnumerable<T>> GetAllAsync(CancellationToken cancellationToken = default)
        => await ReadAsync(async (connection, transaction) =>
            await connection.QueryAsync<T>(
                new CommandDefinition(BuildSelect(null), null, transaction, cancellationToken: cancellationToken))
                .ConfigureAwait(false), cancellationToken).ConfigureAwait(false);

    public async Task<IEnumerable<T>> QueryAsync(string sql, object? param = null, CancellationToken cancellationToken = default)
        => await ReadAsync(async (connection, transaction) =>
            await connection.QueryAsync<T>(
                new CommandDefinition(sql, param, transaction, cancellationToken: cancellationToken))
                .ConfigureAwait(false), cancellationToken).ConfigureAwait(false);

    public async Task<T?> QueryFirstOrDefaultAsync(string sql, object? param = null, CancellationToken cancellationToken = default)
        => await ReadAsync(async (connection, transaction) =>
            await connection.QueryFirstOrDefaultAsync<T>(
                new CommandDefinition(sql, param, transaction, cancellationToken: cancellationToken))
                .ConfigureAwait(false), cancellationToken).ConfigureAwait(false);

    public async Task<TResult?> QueryScalarAsync<TResult>(string sql, object? param = null, CancellationToken cancellationToken = default)
        => await ReadAsync(async (connection, transaction) =>
            await connection.ExecuteScalarAsync<TResult>(
                new CommandDefinition(sql, param, transaction, cancellationToken: cancellationToken))
                .ConfigureAwait(false), cancellationToken).ConfigureAwait(false);

    public async Task<long> CountAsync(string? where = null, object? param = null, CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT COUNT(1) FROM {Quoted} {BuildWhere(where)}";

        return await ReadAsync(async (connection, transaction) =>
        {
            var result = await connection.ExecuteScalarAsync<object>(
                new CommandDefinition(sql, param, transaction, cancellationToken: cancellationToken))
                .ConfigureAwait(false);

            return result is null ? 0L : Convert.ToInt64(result);
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> ExistsAsync(string where, object? param = null, CancellationToken cancellationToken = default)
        => await CountAsync(where, param, cancellationToken).ConfigureAwait(false) > 0;

    /// <summary>
    /// 服务端分页。为避免 SQL 注入，排序字段与条件必须由调用方以白名单方式提供。
    /// </summary>
    public async Task<PagedResult<T>> PagedAsync(
        PagedRequest request,
        string? where = null,
        object? param = null,
        string? orderBy = null,
        CancellationToken cancellationToken = default)
    {
        request ??= new PagedRequest();
        request.Normalize();

        var orderClause = string.IsNullOrWhiteSpace(orderBy)
            ? $"ORDER BY {Dialect.Quote(KeyColumnName)} DESC"
            : $"ORDER BY {orderBy}";

        var countSql = $"SELECT COUNT(1) FROM {Quoted} {BuildWhere(where)}";
        var pageSql = $"{BuildSelect(where)} {orderClause} {Dialect.LimitOffset(request.Offset, request.PageSize)}";

        // 两条查询放在同一条（本次专用的）连接上顺序执行：
        // 共用连接能避免并发读互相踩踏，顺序执行则保证 count 的 DataReader 已读完。
        return await ReadAsync(async (connection, transaction) =>
        {
            var countResult = await connection.ExecuteScalarAsync<object>(
                new CommandDefinition(countSql, param, transaction, cancellationToken: cancellationToken))
                .ConfigureAwait(false);

            var totalCount = countResult is null ? 0L : Convert.ToInt64(countResult);
            if (totalCount == 0) return PagedResult<T>.Empty(request.PageIndex, request.PageSize);

            var items = await connection.QueryAsync<T>(
                new CommandDefinition(pageSql, param, transaction, cancellationToken: cancellationToken))
                .ConfigureAwait(false);

            return PagedResult<T>.Create(items, totalCount, request.PageIndex, request.PageSize);
        }, cancellationToken).ConfigureAwait(false);
    }

    private string BuildSelect(string? where)
    {
        var softDeleteFilter = IsSoftDeletable
            ? $"{Dialect.Quote(nameof(ISoftDelete.IsDeleted))} = 0"
            : null;

        var clauses = new[] { softDeleteFilter, where }.Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
        var whereClause = clauses.Count == 0 ? string.Empty : "WHERE " + string.Join(" AND ", clauses);

        return $"SELECT * FROM {Quoted} {whereClause}";
    }

    private static string BuildWhere(string? where)
        => string.IsNullOrWhiteSpace(where) ? string.Empty : "WHERE " + where;

    #endregion

    #region 写入

    public async Task<long> InsertAsync(T entity, CancellationToken cancellationToken = default)
    {
        ApplyAuditOnInsert(entity);

        var columns = string.Join(", ", CachedProperties.Select(p => Dialect.Quote(p.Name)));
        var parameters = string.Join(", ", CachedProperties.Select(p => $"@{p.Name}"));
        var sql = $"INSERT INTO {Quoted} ({columns}) VALUES ({parameters}); {Dialect.IdentitySelect}";

        var raw = await _uow.Connection.ExecuteScalarAsync<object>(Command(sql, entity, cancellationToken)).ConfigureAwait(false);

        var id = raw is null ? 0L : Convert.ToInt64(raw);
        SetKeyIfAutoIncrement(entity, id);
        return id;
    }

    public async Task<int> InsertManyAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        var list = entities?.ToList() ?? new List<T>();
        if (list.Count == 0) return 0;

        foreach (var entity in list) ApplyAuditOnInsert(entity);

        var columns = string.Join(", ", CachedProperties.Select(p => Dialect.Quote(p.Name)));
        var parameters = string.Join(", ", CachedProperties.Select(p => $"@{p.Name}"));
        var sql = $"INSERT INTO {Quoted} ({columns}) VALUES ({parameters})";

        return await _uow.Connection.ExecuteAsync(Command(sql, list, cancellationToken)).ConfigureAwait(false);
    }

    public async Task<bool> UpdateAsync(T entity, CancellationToken cancellationToken = default)
    {
        if (KeyProperty is null) return false;

        var updatable = CachedProperties
            .Where(p => !string.Equals(p.Name, KeyProperty.Name, StringComparison.OrdinalIgnoreCase))
            .Where(p => p.Name != nameof(IHasAudit.CreatedAt) && p.Name != nameof(IHasAudit.CreatedBy))
            .ToList();

        if (updatable.Count == 0) return false;

        ApplyAuditOnUpdate(entity);

        var setClause = string.Join(", ", updatable.Select(p => $"{Dialect.Quote(p.Name)} = @{p.Name}"));
        var sql = $"UPDATE {Quoted} SET {setClause} WHERE {Dialect.Quote(KeyProperty.Name)} = @{KeyProperty.Name}";

        if (VersionProperty is not null)
        {
            sql += $" AND {Dialect.Quote(VersionProperty.Name)} = @{VersionProperty.Name}";
            var current = Convert.ToInt32(VersionProperty.GetValue(entity) ?? 0);
            VersionProperty.SetValue(entity, current + 1);
        }

        var affected = await _uow.Connection.ExecuteAsync(Command(sql, entity, cancellationToken)).ConfigureAwait(false);
        return affected > 0;
    }

    public async Task<bool> DeleteAsync(object id, CancellationToken cancellationToken = default)
    {
        if (IsSoftDeletable)
        {
            var sql = $"UPDATE {Quoted} SET {Dialect.Quote(nameof(ISoftDelete.IsDeleted))} = 1 " +
                      $"WHERE {Dialect.Quote(KeyColumnName)} = @Id";
            if (HasAudit)
                sql = sql.Replace(
                    $"SET {Dialect.Quote(nameof(ISoftDelete.IsDeleted))} = 1",
                    $"SET {Dialect.Quote(nameof(ISoftDelete.IsDeleted))} = 1, " +
                    $"{Dialect.Quote(nameof(IHasAudit.UpdatedAt))} = {Dialect.NowSql}, " +
                    $"{Dialect.Quote(nameof(IHasAudit.UpdatedBy))} = @User");

            var affected = await _uow.Connection.ExecuteAsync(
                Command(sql, new { Id = id, User = _currentUser?.UserName }, cancellationToken)).ConfigureAwait(false);
            return affected > 0;
        }

        var deleted = await _uow.Connection.ExecuteAsync(
            Command($"DELETE FROM {Quoted} WHERE {Dialect.Quote(KeyColumnName)} = @Id", new { Id = id }, cancellationToken))
            .ConfigureAwait(false);

        return deleted > 0;
    }

    public async Task<int> DeleteManyAsync(string where, object? param = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(where))
            throw new ArgumentException("批量删除必须提供条件，避免误删整表。", nameof(where));

        if (IsSoftDeletable)
        {
            var sql = $"UPDATE {Quoted} SET {Dialect.Quote(nameof(ISoftDelete.IsDeleted))} = 1 {BuildWhere(where)}";
            return await _uow.Connection.ExecuteAsync(Command(sql, param, cancellationToken)).ConfigureAwait(false);
        }

        return await _uow.Connection.ExecuteAsync(
            Command($"DELETE FROM {Quoted} {BuildWhere(where)}", param, cancellationToken)).ConfigureAwait(false);
    }

    public async Task<int> ExecuteAsync(string sql, object? param = null, CancellationToken cancellationToken = default)
        => await _uow.Connection.ExecuteAsync(Command(sql, param, cancellationToken)).ConfigureAwait(false);

    #endregion

    #region 审计与元数据

    private void ApplyAuditOnInsert(T entity)
    {
        if (!HasAudit || entity is not IHasAudit audit) return;

        if (audit.CreatedAt == default) audit.CreatedAt = DateTime.Now;
        if (string.IsNullOrWhiteSpace(audit.CreatedBy)) audit.CreatedBy = _currentUser?.UserName ?? "SYSTEM";
    }

    private void ApplyAuditOnUpdate(T entity)
    {
        if (!HasAudit || entity is not IHasAudit audit) return;

        audit.UpdatedAt = DateTime.Now;
        audit.UpdatedBy = _currentUser?.UserName ?? "SYSTEM";
    }

    private static void SetKeyIfAutoIncrement(T entity, long id)
    {
        if (KeyProperty is null || id <= 0) return;
        if (!KeyProperty.CanWrite) return;

        // 自增主键由数据库生成时，回写实体方便调用方继续使用
        var current = KeyProperty.GetValue(entity);
        if (current is null || Convert.ToInt64(current) == 0)
            KeyProperty.SetValue(entity, Convert.ChangeType(id, KeyProperty.PropertyType));
    }

    private static PropertyInfo[] GetInsertableProperties()
        => typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.CanWrite)
            .Where(p => p.GetCustomAttributes(typeof(IgnoreInsertAttribute), false).Length == 0)
            .Where(p => p.GetCustomAttributes(typeof(VersionAttribute), false).Length == 0)
            .ToArray();

    private static string? ResolveTableName()
        => typeof(T).GetCustomAttributes(typeof(TableAttribute), false)
            .Cast<TableAttribute>()
            .FirstOrDefault()?.Name;

    private static PropertyInfo? ResolveKeyProperty()
        => typeof(T).GetProperties()
            .FirstOrDefault(p => p.GetCustomAttributes(typeof(KeyAttribute), false).Length > 0)
            ?? typeof(T).GetProperties()
                .FirstOrDefault(p => string.Equals(p.Name, "Id", StringComparison.OrdinalIgnoreCase));

    private static PropertyInfo? ResolveVersionProperty()
        => typeof(T).GetProperties()
            .FirstOrDefault(p => p.GetCustomAttributes(typeof(VersionAttribute), false).Length > 0);

    #endregion
}
