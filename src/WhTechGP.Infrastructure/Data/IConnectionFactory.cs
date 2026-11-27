using System.Data;

namespace WhTechGP.Infrastructure.Data;

/// <summary>
/// 数据库连接工厂（多数据库）。
/// 通过 <see cref="ISqlDialect"/> 创建对应提供程序的连接，业务层不再感知具体数据库。
/// </summary>
public interface IConnectionFactory
{
    IDbConnection CreateConnection();

    string ConnectionString { get; }

    DatabaseProvider Provider { get; }

    /// <summary>当前连接的 SQL 方言（仓储生成 SQL 时使用）。</summary>
    ISqlDialect Dialect { get; }

    /// <summary>异步打开一个新连接（Dapper 异步 API 需要 DbConnection）。</summary>
    Task<IDbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}

/// <summary>通用连接工厂实现（由方言决定具体数据库）。</summary>
public sealed class DbConnectionFactory : IConnectionFactory
{
    public string ConnectionString { get; }

    public DatabaseProvider Provider { get; }

    public ISqlDialect Dialect { get; }

    public DbConnectionFactory(string connectionString, ISqlDialect dialect)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("连接字符串不能为空。", nameof(connectionString));

        ConnectionString = connectionString;
        Dialect = dialect ?? throw new ArgumentNullException(nameof(dialect));
        Provider = dialect.Provider;
    }

    public IDbConnection CreateConnection() => Dialect.CreateConnection(ConnectionString);

    public async Task<IDbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = CreateConnection();

        if (connection is System.Data.Common.DbConnection dbConnection)
            await dbConnection.OpenAsync(cancellationToken).ConfigureAwait(false);
        else
            connection.Open();

        return connection;
    }
}
