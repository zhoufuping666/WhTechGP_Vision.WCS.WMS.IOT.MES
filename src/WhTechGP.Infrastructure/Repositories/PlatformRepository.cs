using Dapper;
using WhTechGP.Core;
using WhTechGP.Core.Id;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Data;

namespace WhTechGP.Infrastructure.Repositories;

/// <summary>
/// 平台级仓储：运行配置、告警、审计日志、单据流水号、操作权限。
/// <para>
/// 这些是 MES/WCS/WMS 的公共底座能力，抽到平台层后各业务插件无需重复实现。
/// </para>
/// </summary>
public interface IPlatformRepository
{
    // ---- 运行配置 ----
    Task<IReadOnlyList<SystemSetting>> GetSettingsAsync(CancellationToken cancellationToken = default);
    Task<SystemSetting?> GetSettingAsync(string category, string key, CancellationToken cancellationToken = default);
    Task<string?> GetSettingValueAsync(string category, string key, CancellationToken cancellationToken = default);
    Task<bool> SaveSettingAsync(SystemSetting setting, CancellationToken cancellationToken = default);

    // ---- 告警 ----
    Task<long> RaiseAlarmAsync(AlarmEntry alarm, CancellationToken cancellationToken = default);
    Task<bool> AcknowledgeAlarmAsync(long id, string user, CancellationToken cancellationToken = default);
    Task<int> ClearAlarmsAsync(string? code, string? source, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AlarmEntry>> QueryAlarmsAsync(string? level, string? state, int limit, CancellationToken cancellationToken = default);
    Task<long> CountActiveAlarmsAsync(CancellationToken cancellationToken = default);

    // ---- 审计 ----
    Task<long> InsertAuditAsync(AuditLog log, CancellationToken cancellationToken = default);
    Task<PagedResult<AuditLog>> QueryAuditAsync(PagedRequest request, string? action, string? keyword, CancellationToken cancellationToken = default);

    // ---- 单据流水号 ----
    Task<long> NextSequenceAsync(string key, DateTime businessDate, int step = 1, CancellationToken cancellationToken = default);

    // ---- 权限 ----
    Task<IReadOnlyList<string>> GetPermissionsAsync(IEnumerable<long> roleIds, CancellationToken cancellationToken = default);

    // ---- 角色权限矩阵（菜单 + 操作权限码） ----
    Task<IReadOnlyList<string>> GetRolePermissionsAsync(long roleId, CancellationToken cancellationToken = default);
    Task SetRolePermissionsAsync(long roleId, IEnumerable<string> permissionCodes, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<long>> GetRoleMenuIdsAsync(long roleId, CancellationToken cancellationToken = default);
    Task SetRoleMenusAsync(long roleId, IEnumerable<long> menuIds, CancellationToken cancellationToken = default);
    Task<int> CountUsersInRoleAsync(long roleId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetAllPermissionCodesAsync(CancellationToken cancellationToken = default);

    // ---- 建表 ----
    Task EnsurePlatformTablesAsync(CancellationToken cancellationToken = default);
}

public class PlatformRepository : IPlatformRepository
{
    private readonly IUnitOfWork _uow;
    private readonly ISqlDialect _dialect;

    public PlatformRepository(IUnitOfWork uow)
    {
        _uow = uow;
        _dialect = uow.Dialect;
    }

    private string Q(string name) => _dialect.Quote(name);

    /// <summary>统一构造带取消令牌的 Dapper 命令，确保调用方传入的 CancellationToken 真正生效。</summary>
    private CommandDefinition Cmd(string sql, object? param, CancellationToken cancellationToken)
        => new(sql, param, _uow.Transaction, cancellationToken: cancellationToken);

    #region 运行配置

    public async Task<IReadOnlyList<SystemSetting>> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _uow.Connection.QueryAsync<SystemSetting>(
            Cmd($"SELECT * FROM {Q("settings")} ORDER BY {Q("Category")}, {Q("Key")}", null, cancellationToken));

        return rows.ToList();
    }

    public async Task<SystemSetting?> GetSettingAsync(string category, string key, CancellationToken cancellationToken = default)
        => await _uow.Connection.QueryFirstOrDefaultAsync<SystemSetting>(
            Cmd($"SELECT * FROM {Q("settings")} WHERE {Q("Category")} = @Category AND {Q("Key")} = @Key {_dialect.Limit(1)}",
                new { Category = category, Key = key }, cancellationToken));

    public async Task<string?> GetSettingValueAsync(string category, string key, CancellationToken cancellationToken = default)
        => (await GetSettingAsync(category, key, cancellationToken))?.Value;

    public async Task<bool> SaveSettingAsync(SystemSetting setting, CancellationToken cancellationToken = default)
    {
        var exists = await GetSettingAsync(setting.Category, setting.Key, cancellationToken);

        if (exists is null)
        {
            var sql = $"INSERT INTO {Q("settings")} ({Q("Category")}, {Q("Key")}, {Q("Value")}, {Q("ValueType")}, " +
                      $"{Q("DefaultValue")}, {Q("Description")}, {Q("IsEditable")}, {Q("UpdatedAt")}, {Q("UpdatedBy")}) " +
                      $"VALUES (@Category, @Key, @Value, @ValueType, @DefaultValue, @Description, @IsEditable, {_dialect.NowSql}, @UpdatedBy)";

            return await _uow.Connection.ExecuteAsync(Cmd(sql, setting, cancellationToken)) > 0;
        }

        var update = $"UPDATE {Q("settings")} SET {Q("Value")} = @Value, {Q("ValueType")} = @ValueType, " +
                     $"{Q("Description")} = @Description, {Q("UpdatedAt")} = {_dialect.NowSql}, {Q("UpdatedBy")} = @UpdatedBy " +
                     $"WHERE {Q("Id")} = @Id";

        setting.Id = exists.Id;
        return await _uow.Connection.ExecuteAsync(Cmd(update, setting, cancellationToken)) > 0;
    }

    #endregion

    #region 告警

    /// <summary>
    /// 触发告警。相同 Code 且未消除的告警不重复插入，只累加次数并刷新时间与内容，
    /// 避免设备抖动时刷出成千上万条重复记录（工业现场最常见的「日志风暴」）。
    /// </summary>
    public async Task<long> RaiseAlarmAsync(AlarmEntry alarm, CancellationToken cancellationToken = default)
    {
        var active = await _uow.Connection.QueryFirstOrDefaultAsync<AlarmEntry>(
            Cmd($"SELECT * FROM {Q("alarms")} WHERE {Q("Code")} = @Code AND {Q("State")} <> @Cleared {_dialect.Limit(1)}",
                new { alarm.Code, Cleared = nameof(AlarmState.Cleared) }, cancellationToken));

        if (active is not null)
        {
            var sql = $"UPDATE {Q("alarms")} SET {Q("Count")} = {Q("Count")} + 1, {Q("Message")} = @Message, " +
                      $"{Q("Level")} = @Level, {Q("Data")} = @Data, {Q("OccurredAt")} = @OccurredAt, " +
                      $"{Q("State")} = @State WHERE {Q("Id")} = @Id";

            await _uow.Connection.ExecuteAsync(Cmd(sql, new
            {
                alarm.Message,
                alarm.Level,
                alarm.Data,
                alarm.OccurredAt,
                State = nameof(AlarmState.Active),
                Id = active.Id,
            }, cancellationToken));

            return active.Id;
        }

        alarm.State = nameof(AlarmState.Active);
        alarm.Count = 1;

        var insert = $"INSERT INTO {Q("alarms")} ({Q("Code")}, {Q("Source")}, {Q("Level")}, {Q("Message")}, {Q("State")}, " +
                     $"{Q("Count")}, {Q("OccurredAt")}, {Q("Data")}) " +
                     $"VALUES (@Code, @Source, @Level, @Message, @State, @Count, @OccurredAt, @Data); {_dialect.IdentitySelect}";

        var raw = await _uow.Connection.ExecuteScalarAsync<object>(Cmd(insert, alarm, cancellationToken));
        return raw is null ? 0 : Convert.ToInt64(raw);
    }

    public async Task<bool> AcknowledgeAlarmAsync(long id, string user, CancellationToken cancellationToken = default)
    {
        var sql = $"UPDATE {Q("alarms")} SET {Q("State")} = @State, {Q("AcknowledgedAt")} = {_dialect.NowSql}, " +
                  $"{Q("AcknowledgedBy")} = @User WHERE {Q("Id")} = @Id AND {Q("State")} = @Active";

        var affected = await _uow.Connection.ExecuteAsync(Cmd(sql, new
        {
            State = nameof(AlarmState.Acknowledged),
            Active = nameof(AlarmState.Active),
            User = user,
            Id = id,
        }, cancellationToken));

        return affected > 0;
    }

    public async Task<int> ClearAlarmsAsync(string? code, string? source, CancellationToken cancellationToken = default)
    {
        var conditions = new List<string> { $"{Q("State")} <> @Cleared" };
        if (!string.IsNullOrWhiteSpace(code)) conditions.Add($"{Q("Code")} = @Code");
        if (!string.IsNullOrWhiteSpace(source)) conditions.Add($"{Q("Source")} = @Source");

        var sql = $"UPDATE {Q("alarms")} SET {Q("State")} = @Cleared, {Q("ClearedAt")} = {_dialect.NowSql} " +
                  $"WHERE {string.Join(" AND ", conditions)}";

        return await _uow.Connection.ExecuteAsync(Cmd(sql, new
        {
            Cleared = nameof(AlarmState.Cleared),
            Code = code,
            Source = source,
        }, cancellationToken));
    }

    public async Task<IReadOnlyList<AlarmEntry>> QueryAlarmsAsync(
        string? level,
        string? state,
        int limit,
        CancellationToken cancellationToken = default)
    {
        if (limit <= 0) limit = 200;

        var conditions = new List<string>();
        if (!string.IsNullOrWhiteSpace(level)) conditions.Add($"{Q("Level")} = @Level");
        if (!string.IsNullOrWhiteSpace(state)) conditions.Add($"{Q("State")} = @State");

        var where = conditions.Count == 0 ? string.Empty : "WHERE " + string.Join(" AND ", conditions);

        var sql = $"SELECT * FROM {Q("alarms")} {where} ORDER BY {Q("OccurredAt")} DESC {_dialect.Limit(limit)}";

        var rows = await _uow.Connection.QueryAsync<AlarmEntry>(
            Cmd(sql, new { Level = level, State = state }, cancellationToken));
        return rows.ToList();
    }

    public async Task<long> CountActiveAlarmsAsync(CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT COUNT(1) FROM {Q("alarms")} WHERE {Q("State")} <> @Cleared";
        var raw = await _uow.Connection.ExecuteScalarAsync<object>(
            Cmd(sql, new { Cleared = nameof(AlarmState.Cleared) }, cancellationToken));
        return raw is null ? 0 : Convert.ToInt64(raw);
    }

    #endregion

    #region 审计

    public async Task<long> InsertAuditAsync(AuditLog log, CancellationToken cancellationToken = default)
    {
        var sql = $"INSERT INTO {Q("audit_logs")} ({Q("UserId")}, {Q("UserName")}, {Q("Action")}, {Q("EntityName")}, " +
                  $"{Q("EntityId")}, {Q("Description")}, {Q("OldValue")}, {Q("NewValue")}, {Q("IpAddress")}, {Q("CreatedAt")}) " +
                  $"VALUES (@UserId, @UserName, @Action, @EntityName, @EntityId, @Description, @OldValue, @NewValue, @IpAddress, @CreatedAt); " +
                  _dialect.IdentitySelect;

        var raw = await _uow.Connection.ExecuteScalarAsync<object>(Cmd(sql, log, cancellationToken));
        return raw is null ? 0 : Convert.ToInt64(raw);
    }

    public async Task<PagedResult<AuditLog>> QueryAuditAsync(
        PagedRequest request,
        string? action,
        string? keyword,
        CancellationToken cancellationToken = default)
    {
        request ??= new PagedRequest();
        request.Normalize();

        var conditions = new List<string>();
        if (!string.IsNullOrWhiteSpace(action)) conditions.Add($"{Q("Action")} = @Action");
        if (!string.IsNullOrWhiteSpace(keyword)) conditions.Add($"({Q("UserName")} LIKE @Keyword OR {Q("Description")} LIKE @Keyword)");

        var where = conditions.Count == 0 ? string.Empty : "WHERE " + string.Join(" AND ", conditions);
        var parameters = new { Action = action, Keyword = $"%{keyword}%" };

        var countRaw = await _uow.Connection.ExecuteScalarAsync<object>(
            Cmd($"SELECT COUNT(1) FROM {Q("audit_logs")} {where}", parameters, cancellationToken));

        var total = countRaw is null ? 0 : Convert.ToInt64(countRaw);
        if (total == 0) return PagedResult<AuditLog>.Empty(request.PageIndex, request.PageSize);

        var sql = $"SELECT * FROM {Q("audit_logs")} {where} ORDER BY {Q("CreatedAt")} DESC " +
                  _dialect.LimitOffset(request.Offset, request.PageSize);

        var rows = await _uow.Connection.QueryAsync<AuditLog>(Cmd(sql, parameters, cancellationToken));
        return PagedResult<AuditLog>.Create(rows, total, request.PageIndex, request.PageSize);
    }

    #endregion

    #region 单据流水号

    /// <summary>
    /// 取下一个流水号：先尝试原子自增，不存在则插入初始值，冲突时重试。
    /// 保证多客户端并发开单不重号。
    /// </summary>
    public async Task<long> NextSequenceAsync(string key, DateTime businessDate, int step = 1, CancellationToken cancellationToken = default)
    {
        if (step <= 0) step = 1;

        var date = businessDate.Date;

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var update = $"UPDATE {Q("sequences")} SET {Q("CurrentValue")} = {Q("CurrentValue")} + @Step, " +
                         $"{Q("UpdatedAt")} = {_dialect.NowSql} WHERE {Q("SeqKey")} = @Key AND {Q("BusinessDate")} = @Date";

            var affected = await _uow.Connection.ExecuteAsync(
                Cmd(update, new { Step = step, Key = key, Date = date }, cancellationToken));

            if (affected == 0)
            {
                var insert = $"INSERT INTO {Q("sequences")} ({Q("SeqKey")}, {Q("BusinessDate")}, {Q("CurrentValue")}, {Q("UpdatedAt")}) " +
                             $"VALUES (@Key, @Date, @Step, {_dialect.NowSql})";

                try
                {
                    await _uow.Connection.ExecuteAsync(
                        Cmd(insert, new { Key = key, Date = date, Step = step }, cancellationToken));
                    return step;
                }
                catch
                {
                    // 并发插入冲突：下一轮重试走自增分支
                    continue;
                }
            }

            var select = $"SELECT {Q("CurrentValue")} FROM {Q("sequences")} WHERE {Q("SeqKey")} = @Key AND {Q("BusinessDate")} = @Date {_dialect.Limit(1)}";
            var raw = await _uow.Connection.ExecuteScalarAsync<object>(
                Cmd(select, new { Key = key, Date = date }, cancellationToken));
            return raw is null ? step : Convert.ToInt64(raw);
        }

        throw new InvalidOperationException($"获取流水号失败：{key} / {date:yyyy-MM-dd}");
    }

    #endregion

    #region 权限

    public async Task<IReadOnlyList<string>> GetPermissionsAsync(IEnumerable<long> roleIds, CancellationToken cancellationToken = default)
    {
        var ids = roleIds?.Distinct().ToList() ?? new List<long>();
        if (ids.Count == 0) return Array.Empty<string>();

        var sql = $"SELECT DISTINCT {Q("PermissionCode")} FROM {Q("role_permissions")} WHERE {Q("RoleId")} IN @RoleIds";
        var codes = await _uow.Connection.QueryAsync<string>(
            Cmd(sql, new { RoleIds = ids }, cancellationToken));

        return codes.Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
    }

    // ---------------------------------------------------------------- 角色权限矩阵

    public async Task<IReadOnlyList<string>> GetRolePermissionsAsync(long roleId, CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT {Q("PermissionCode")} FROM {Q("role_permissions")} WHERE {Q("RoleId")} = @RoleId";
        var codes = await _uow.Connection.QueryAsync<string>(
            Cmd(sql, new { RoleId = roleId }, cancellationToken));
        return codes.Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
    }

    public async Task SetRolePermissionsAsync(long roleId, IEnumerable<string> permissionCodes, CancellationToken cancellationToken = default)
    {
        var codes = permissionCodes
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        await _uow.Connection.ExecuteAsync(
            Cmd($"DELETE FROM {Q("role_permissions")} WHERE {Q("RoleId")} = @RoleId", new { RoleId = roleId }, cancellationToken));

        var insert = $"INSERT INTO {Q("role_permissions")} ({Q("RoleId")}, {Q("PermissionCode")}) VALUES (@RoleId, @Code)";
        foreach (var code in codes)
        {
            await _uow.Connection.ExecuteAsync(
                Cmd(insert, new { RoleId = roleId, Code = code }, cancellationToken));
        }
    }

    public async Task<IReadOnlyList<long>> GetRoleMenuIdsAsync(long roleId, CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT {Q("MenuId")} FROM {Q("role_menus")} WHERE {Q("RoleId")} = @RoleId";
        var ids = await _uow.Connection.QueryAsync<long>(
            Cmd(sql, new { RoleId = roleId }, cancellationToken));
        return ids.ToList();
    }

    public async Task SetRoleMenusAsync(long roleId, IEnumerable<long> menuIds, CancellationToken cancellationToken = default)
    {
        var ids = menuIds.Distinct().ToArray();

        await _uow.Connection.ExecuteAsync(
            Cmd($"DELETE FROM {Q("role_menus")} WHERE {Q("RoleId")} = @RoleId", new { RoleId = roleId }, cancellationToken));

        foreach (var id in ids)
        {
            await _uow.Connection.ExecuteAsync(
                Cmd($"INSERT INTO {Q("role_menus")} ({Q("RoleId")}, {Q("MenuId")}) VALUES (@RoleId, @MenuId)",
                    new { RoleId = roleId, MenuId = id }, cancellationToken));
        }
    }

    public async Task<int> CountUsersInRoleAsync(long roleId, CancellationToken cancellationToken = default)
    {
        var raw = await _uow.Connection.ExecuteScalarAsync<object>(
            Cmd($"SELECT COUNT(1) FROM {Q("user_roles")} WHERE {Q("RoleId")} = @RoleId", new { RoleId = roleId }, cancellationToken));

        return raw is null ? 0 : Convert.ToInt32(raw);
    }

    /// <summary>库中出现过的全部权限码（含界面上手工添加的历史值）。</summary>
    public async Task<IReadOnlyList<string>> GetAllPermissionCodesAsync(CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT DISTINCT {Q("PermissionCode")} FROM {Q("role_permissions")}";
        var codes = await _uow.Connection.QueryAsync<string>(Cmd(sql, null, cancellationToken));
        return codes.Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
    }

    #endregion

    #region 建表

    /// <summary>
    /// 确保平台表存在。新部署或切换数据库时无需手工执行脚本，
    /// 这也是 DbInitializer 之外的第二道保险（平台表缺失不该拖垮业务启动）。
    /// </summary>
    public async Task EnsurePlatformTablesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureTableAsync("settings", $@"
            {_dialect.AutoIncrementColumn("Id")},
            {Q("Category")} {Text(64)} NOT NULL DEFAULT 'General',
            {Q("Key")} {Text(128)} NOT NULL,
            {Q("Value")} {LongText()} NULL,
            {Q("ValueType")} {Text(32)} NOT NULL DEFAULT 'String',
            {Q("DefaultValue")} {LongText()} NULL,
            {Q("Description")} {Text(512)} NULL,
            {Q("IsEditable")} {Bool()} NOT NULL DEFAULT 1,
            {Q("UpdatedAt")} {DateTimeType()} NULL,
            {Q("UpdatedBy")} {Text(64)} NULL", cancellationToken);

        await EnsureTableAsync("alarms", $@"
            {_dialect.AutoIncrementColumn("Id")},
            {Q("Code")} {Text(128)} NOT NULL,
            {Q("Source")} {Text(128)} NOT NULL DEFAULT '',
            {Q("Level")} {Text(32)} NOT NULL DEFAULT 'Error',
            {Q("Message")} {Text(1024)} NOT NULL DEFAULT '',
            {Q("State")} {Text(32)} NOT NULL DEFAULT 'Active',
            {Q("Count")} {Int()} NOT NULL DEFAULT 1,
            {Q("OccurredAt")} {DateTimeType()} NOT NULL,
            {Q("AcknowledgedAt")} {DateTimeType()} NULL,
            {Q("AcknowledgedBy")} {Text(64)} NULL,
            {Q("ClearedAt")} {DateTimeType()} NULL,
            {Q("Data")} {LongText()} NULL", cancellationToken);

        await EnsureTableAsync("audit_logs", $@"
            {_dialect.AutoIncrementColumn("Id")},
            {Q("UserId")} {BigInt()} NULL,
            {Q("UserName")} {Text(64)} NULL,
            {Q("Action")} {Text(32)} NOT NULL DEFAULT 'Update',
            {Q("EntityName")} {Text(128)} NULL,
            {Q("EntityId")} {Text(64)} NULL,
            {Q("Description")} {Text(1024)} NULL,
            {Q("OldValue")} {LongText()} NULL,
            {Q("NewValue")} {LongText()} NULL,
            {Q("IpAddress")} {Text(64)} NULL,
            {Q("CreatedAt")} {DateTimeType()} NOT NULL", cancellationToken);

        await EnsureTableAsync("sequences", $@"
            {_dialect.AutoIncrementColumn("Id")},
            {Q("SeqKey")} {Text(64)} NOT NULL,
            {Q("BusinessDate")} {DateTimeType()} NOT NULL,
            {Q("CurrentValue")} {BigInt()} NOT NULL DEFAULT 0,
            {Q("UpdatedAt")} {DateTimeType()} NULL", cancellationToken);

        await EnsureTableAsync("role_permissions", $@"
            {_dialect.AutoIncrementColumn("Id")},
            {Q("RoleId")} {BigInt()} NOT NULL,
            {Q("PermissionCode")} {Text(128)} NOT NULL,
            {Q("Description")} {Text(256)} NULL", cancellationToken);
    }

    private async Task EnsureTableAsync(string tableName, string columns, CancellationToken cancellationToken = default)
    {
        var exists = await _uow.Connection.ExecuteScalarAsync<object>(
            Cmd(_dialect.TableExistsSql(tableName), null, cancellationToken));

        var count = exists is null ? 0 : Convert.ToInt64(exists);
        if (count > 0) return;

        await _uow.Connection.ExecuteAsync(
            Cmd($"CREATE TABLE {_dialect.Quote(tableName)} ({columns})", null, cancellationToken));
    }

    private string Text(int length) => _dialect.Provider == DatabaseProvider.MySql
        ? $"VARCHAR({length})"
        : $"NVARCHAR({length})";

    private string LongText() => _dialect.Provider switch
    {
        DatabaseProvider.MySql => "TEXT",
        DatabaseProvider.SqlServer => "NVARCHAR(MAX)",
        _ => "TEXT",
    };

    private string Int() => "INT";

    private string BigInt() => "BIGINT";

    private string Bool() => _dialect.Provider == DatabaseProvider.SqlServer ? "BIT" : "TINYINT(1)";

    private string DateTimeType() => _dialect.Provider switch
    {
        DatabaseProvider.MySql => "DATETIME",
        DatabaseProvider.SqlServer => "DATETIME2",
        _ => "TEXT",
    };

    #endregion
}
