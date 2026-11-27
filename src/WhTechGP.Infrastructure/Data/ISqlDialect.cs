using System.Data;
using System.Data.Common;

namespace WhTechGP.Infrastructure.Data;

/// <summary>支持的数据库类型。</summary>
public enum DatabaseProvider
{
    MySql = 0,
    SqlServer = 1,
    Sqlite = 2,
}

/// <summary>
/// SQL 方言：把「标识符引用、分页、自增主键回读、当前时间、建库」等
/// 各数据库不一致的部分抽象出来，让仓储与业务 SQL 保持数据库无关。
/// <para>
/// 这是平台能同时用于 MES（常配 SQL Server）、WCS 现场机（常配 SQLite 本地缓存）
/// 与云端部署（MySQL）的前提。
/// </para>
/// </summary>
public interface ISqlDialect
{
    DatabaseProvider Provider { get; }

    /// <summary>参数前缀（MySQL/SQLite 为 @，SQL Server 为 @）。</summary>
    string ParameterPrefix { get; }

    /// <summary>引用标识符（MySQL 用反引号，SQL Server/SQLite 用方括号或双引号）。</summary>
    string Quote(string identifier);

    /// <summary>生成 <c>LIMIT n</c> / <c>TOP n</c> 片段。</summary>
    string Limit(int count);

    /// <summary>生成分页片段（需自行拼接 ORDER BY）。</summary>
    string LimitOffset(int offset, int take);

    /// <summary>插入后回读自增主键的 SQL（追加在 INSERT 语句之后）。</summary>
    string IdentitySelect { get; }

    /// <summary>数据库当前时间表达式。</summary>
    string NowSql { get; }

    /// <summary>自增主键列定义（建表用）。</summary>
    string AutoIncrementColumn(string name = "Id");

    /// <summary>判断表是否存在的 SQL（返回单行单列）。</summary>
    string TableExistsSql(string tableName);

    /// <summary>判断列是否存在的 SQL（返回单行单列）。用于老库平滑加列。</summary>
    string ColumnExistsSql(string tableName, string columnName);

    /// <summary>判断索引是否存在的 SQL（返回单行单列）。用于老库平滑补唯一约束。</summary>
    string IndexExistsSql(string tableName, string indexName);

    /// <summary>创建唯一索引的 SQL（列名需已按方言引用）。</summary>
    string CreateUniqueIndexSql(string tableName, string indexName, string quotedColumns);

    /// <summary>删除索引的 SQL（索引名需已按方言引用）。语义变更时需要先删后建。</summary>
    string DropIndexSql(string tableName, string indexName);

    /// <summary>
    /// 重命名列的 SQL。用于把历史列名（如代码生成器留下的 <c>Name3</c> / <c>Department2</c>）
    /// 平滑改成语义化列名，而不是「加一列新名 + 留下一列旧名」——
    /// 后者会让老库里的数据全部留在旧列上，界面看起来就是「数据没了」。
    /// </summary>
    string RenameColumnSql(string tableName, string oldColumn, string newColumn);

    /// <summary>建库语句（SQLite 返回 null，表示无需建库）。</summary>
    string? CreateDatabaseSql(string databaseName);

    /// <summary>创建物理连接。</summary>
    IDbConnection CreateConnection(string connectionString);

    /// <summary>UPSERT 语句（并发安全的流水号/配置写入依赖它）。</summary>
    string Upsert(string table, string keyColumns, string updateColumns);
}

/// <summary>方言公共基类：实现各库一致的部分。</summary>
public abstract class SqlDialectBase : ISqlDialect
{
    public abstract DatabaseProvider Provider { get; }

    public virtual string ParameterPrefix => "@";

    public abstract string Quote(string identifier);

    public abstract string Limit(int count);

    public abstract string LimitOffset(int offset, int take);

    public abstract string IdentitySelect { get; }

    public abstract string NowSql { get; }

    public abstract string AutoIncrementColumn(string name = "Id");

    public string TableExistsSql(string tableName) => Provider switch
    {
        DatabaseProvider.MySql => $"SELECT COUNT(1) FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name = '{tableName}'",
        DatabaseProvider.SqlServer => $"SELECT COUNT(1) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = '{tableName}'",
        DatabaseProvider.Sqlite => $"SELECT COUNT(1) FROM sqlite_master WHERE type='table' AND name='{tableName}'",
        _ => throw new NotSupportedException(),
    };

    public string ColumnExistsSql(string tableName, string columnName) => Provider switch
    {
        DatabaseProvider.MySql =>
            $"SELECT COUNT(1) FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = '{tableName}' AND column_name = '{columnName}'",
        DatabaseProvider.SqlServer =>
            $"SELECT COUNT(1) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = '{tableName}' AND COLUMN_NAME = '{columnName}'",
        DatabaseProvider.Sqlite =>
            $"SELECT COUNT(1) FROM pragma_table_info('{tableName}') WHERE name = '{columnName}'",
        _ => throw new NotSupportedException(),
    };

    public virtual string? CreateDatabaseSql(string databaseName) => null;

    public string IndexExistsSql(string tableName, string indexName) => Provider switch
    {
        DatabaseProvider.MySql =>
            $"SELECT COUNT(1) FROM information_schema.statistics WHERE table_schema = DATABASE() AND table_name = '{tableName}' AND index_name = '{indexName}'",
        DatabaseProvider.SqlServer =>
            $"SELECT COUNT(1) FROM sys.indexes WHERE name = '{indexName}' AND object_id = OBJECT_ID(N'{tableName}')",
        DatabaseProvider.Sqlite =>
            $"SELECT COUNT(1) FROM sqlite_master WHERE type='index' AND name='{indexName}'",
        _ => throw new NotSupportedException(),
    };

    public virtual string CreateUniqueIndexSql(string tableName, string indexName, string quotedColumns)
        => $"CREATE UNIQUE INDEX {Quote(indexName)} ON {Quote(tableName)} ({quotedColumns})";

    /// <summary>
    /// 删除索引。MySQL / SQL Server 必须带表名，SQLite 不允许带表名，
    /// 由各方言覆写（默认按「带表名」生成，覆盖 MySQL 与 SQL Server）。
    /// </summary>
    public virtual string DropIndexSql(string tableName, string indexName)
        => $"DROP INDEX {Quote(indexName)} ON {Quote(tableName)}";

    /// <summary>
    /// 重命名列。MySQL 8 / SQLite 3.25+ 都用标准 <c>RENAME COLUMN</c>；
    /// SQL Server 没有该语法，必须走 <c>sp_rename</c>。
    /// </summary>
    public virtual string RenameColumnSql(string tableName, string oldColumn, string newColumn)
    {
        var rename = $"ALTER TABLE {Quote(tableName)} RENAME COLUMN {Quote(oldColumn)} TO {Quote(newColumn)}";

        return Provider switch
        {
            DatabaseProvider.SqlServer =>
                $"EXEC sp_rename '{tableName}.{oldColumn}', '{newColumn}', 'COLUMN'",
            _ => rename,
        };
    }

    public abstract IDbConnection CreateConnection(string connectionString);

    public abstract string Upsert(string table, string keyColumns, string updateColumns);

    protected static void EnsurePositive(int value, string name)
    {
        if (value < 0) throw new ArgumentOutOfRangeException(name, value, "不能为负数。");
    }
}

/// <summary>MySQL 方言。</summary>
public sealed class MySqlDialect : SqlDialectBase
{
    public static readonly MySqlDialect Instance = new();

    public override DatabaseProvider Provider => DatabaseProvider.MySql;

    public override string Quote(string identifier) => $"`{identifier}`";

    public override string Limit(int count)
    {
        EnsurePositive(count, nameof(count));
        return $"LIMIT {count}";
    }

    public override string LimitOffset(int offset, int take)
    {
        EnsurePositive(offset, nameof(offset));
        EnsurePositive(take, nameof(take));
        return $"LIMIT {take} OFFSET {offset}";
    }

    public override string IdentitySelect => "SELECT LAST_INSERT_ID();";

    public override string NowSql => "NOW()";

    public override string AutoIncrementColumn(string name = "Id")
        => $"{Quote(name)} BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY";

    public override string? CreateDatabaseSql(string databaseName)
        => $"CREATE DATABASE IF NOT EXISTS {Quote(databaseName)} DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci;";

    public override IDbConnection CreateConnection(string connectionString)
        => new MySql.Data.MySqlClient.MySqlConnection(connectionString);

    public override string Upsert(string table, string keyColumns, string updateColumns)
        => $"INSERT INTO {Quote(table)} ({keyColumns}, {updateColumns}) VALUES (@{keyColumns}, @{updateColumns}) " +
           $"ON DUPLICATE KEY UPDATE {updateColumns} = VALUES({updateColumns})";
}

/// <summary>SQL Server 方言（MES 常见部署）。</summary>
public sealed class SqlServerDialect : SqlDialectBase
{
    public static readonly SqlServerDialect Instance = new();

    public override DatabaseProvider Provider => DatabaseProvider.SqlServer;

    public override string Quote(string identifier) => $"[{identifier}]";

    public override string Limit(int count)
    {
        EnsurePositive(count, nameof(count));
        return $"TOP ({count})";
    }

    public override string LimitOffset(int offset, int take)
    {
        EnsurePositive(offset, nameof(offset));
        EnsurePositive(take, nameof(take));
        // SQL Server 2012+，必须配合 ORDER BY 使用
        return $"OFFSET {offset} ROWS FETCH NEXT {take} ROWS ONLY";
    }

    public override string IdentitySelect => "SELECT SCOPE_IDENTITY();";

    public override string NowSql => "GETDATE()";

    public override string AutoIncrementColumn(string name = "Id")
        => $"{Quote(name)} BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY";

    public override IDbConnection CreateConnection(string connectionString)
        => new System.Data.SqlClient.SqlConnection(connectionString);

    public override string Upsert(string table, string keyColumns, string updateColumns)
        => $"MERGE {Quote(table)} AS target USING (SELECT @{keyColumns} AS {keyColumns}, @{updateColumns} AS {updateColumns}) AS source " +
           $"ON target.{Quote(keyColumns)} = source.{Quote(keyColumns)} " +
           $"WHEN MATCHED THEN UPDATE SET {Quote(updateColumns)} = source.{Quote(updateColumns)} " +
           $"WHEN NOT MATCHED THEN INSERT ({Quote(keyColumns)}, {Quote(updateColumns)}) VALUES (source.{Quote(keyColumns)}, source.{Quote(updateColumns)});";
}

/// <summary>SQLite 方言（WCS 现场机本地缓存 / 单机部署）。</summary>
public sealed class SqliteDialect : SqlDialectBase
{
    public static readonly SqliteDialect Instance = new();

    public override DatabaseProvider Provider => DatabaseProvider.Sqlite;

    public override string Quote(string identifier) => $"\"{identifier}\"";

    /// <summary>SQLite 的 DROP INDEX 不接受 ON 表名。</summary>
    public override string DropIndexSql(string tableName, string indexName)
        => $"DROP INDEX {Quote(indexName)}";

    public override string Limit(int count)
    {
        EnsurePositive(count, nameof(count));
        return $"LIMIT {count}";
    }

    public override string LimitOffset(int offset, int take)
    {
        EnsurePositive(offset, nameof(offset));
        EnsurePositive(take, nameof(take));
        return $"LIMIT {take} OFFSET {offset}";
    }

    public override string IdentitySelect => "SELECT last_insert_rowid();";

    public override string NowSql => "datetime('now','localtime')";

    public override string AutoIncrementColumn(string name = "Id")
        => $"{Quote(name)} INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT";

    public override IDbConnection CreateConnection(string connectionString)
        => new Microsoft.Data.Sqlite.SqliteConnection(connectionString);

    public override string Upsert(string table, string keyColumns, string updateColumns)
        => $"INSERT INTO {Quote(table)} ({Quote(keyColumns)}, {Quote(updateColumns)}) VALUES (@{keyColumns}, @{updateColumns}) " +
           $"ON CONFLICT({Quote(keyColumns)}) DO UPDATE SET {Quote(updateColumns)} = excluded.{Quote(updateColumns)}";
}

/// <summary>方言工厂：按配置或连接串推断数据库类型。</summary>
public static class SqlDialectFactory
{
    public static ISqlDialect Create(DatabaseProvider provider) => provider switch
    {
        DatabaseProvider.MySql => MySqlDialect.Instance,
        DatabaseProvider.SqlServer => SqlServerDialect.Instance,
        DatabaseProvider.Sqlite => SqliteDialect.Instance,
        _ => throw new NotSupportedException($"不支持的数据库提供程序：{provider}"),
    };

    public static ISqlDialect Create(string? providerName) => Create(Parse(providerName));

    public static DatabaseProvider Parse(string? providerName)
    {
        if (string.IsNullOrWhiteSpace(providerName)) return DatabaseProvider.MySql;

        return providerName.Trim().ToLowerInvariant() switch
        {
            "mysql" or "mariadb" => DatabaseProvider.MySql,
            "sqlserver" or "mssql" or "microsoft.data.sqlclient" or "system.data.sqlclient" => DatabaseProvider.SqlServer,
            "sqlite" or "microsoft.data.sqlite" => DatabaseProvider.Sqlite,
            _ => throw new NotSupportedException($"无法识别的数据库提供程序：{providerName}"),
        };
    }

    /// <summary>从连接串特征推断（未显式配置 Provider 时的兜底）。</summary>
    public static DatabaseProvider Infer(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) return DatabaseProvider.MySql;

        if (connectionString.Contains("Data Source", StringComparison.OrdinalIgnoreCase)
            && connectionString.Contains(".db", StringComparison.OrdinalIgnoreCase))
            return DatabaseProvider.Sqlite;

        if (connectionString.Contains("Server", StringComparison.OrdinalIgnoreCase)
            && !connectionString.Contains("Uid", StringComparison.OrdinalIgnoreCase)
            && !connectionString.Contains("User Id", StringComparison.OrdinalIgnoreCase))
            return DatabaseProvider.SqlServer;

        return DatabaseProvider.MySql;
    }
}

/// <summary>
/// 方言相关的 DbConnection 扩展：把分页查询收敛为一处，
/// 避免各仓储手写 LIMIT / OFFSET 造成跨库不兼容。
/// </summary>
public static class DbConnectionDialectExtensions
{
    public static IDbConnection Unwrap(this IDbConnection connection)
        => connection is DbConnection db ? db : connection;
}
