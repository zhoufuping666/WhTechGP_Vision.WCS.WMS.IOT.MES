using System.Data;
using System.Data.Common;

namespace WhTechGP.Infrastructure.Data;

/// <summary>
/// 工作单元：管理一次业务操作中的数据库连接与事务生命周期。
/// 所有仓储操作通过 UoW 获取连接与事务，保证原子性。
/// </summary>
public interface IUnitOfWork : IDisposable, IAsyncDisposable
{
    IDbConnection Connection { get; }

    /// <summary>
    /// 取一个「本次查询专用」的连接。
    /// <para>
    /// 为什么需要它：桌面端没有 HTTP 请求边界，<see cref="IUnitOfWork"/> 虽然注册为
    /// Scoped，实际等价于单例 —— 所有页面的 ViewModel 共享同一个连接。
    /// 而 MySQL 的连接不允许同时存在两个未读完的 DataReader，
    /// 于是「页面 A 还在加载时切到页面 B」就会抛
    /// <c>There is already an open DataReader associated with this Connection</c>，
    /// 界面表现为表格空白、状态栏提示加载失败。
    /// </para>
    /// <para>
    /// 规则：<b>有活动事务时必须复用事务连接</b>（否则会脱离事务），
    /// 无事务时返回一个全新的短连接，用完即释放，从根上避免读操作互相踩踏。
    /// 返回值需要调用方负责释放（用 <c>using</c> 或 await using）。
    /// </para>
    /// </summary>
    (IDbConnection Connection, bool OwnsConnection) AcquireReadConnection();

    IDbTransaction? Transaction { get; }

    /// <summary>当前 SQL 方言（供仓储生成跨库 SQL）。</summary>
    ISqlDialect Dialect { get; }

    /// <summary>是否已开启事务。</summary>
    bool HasTransaction { get; }

    /// <summary>开始事务（幂等：已有事务时不会重复开启）。</summary>
    void BeginTransaction();

    /// <summary>异步开始事务。</summary>
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);

    void Commit();

    void Rollback();

    Task CommitAsync(CancellationToken cancellationToken = default);

    Task RollbackAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 事务包装器：自动开启事务，成功提交、异常回滚。
    /// 替代业务代码里手写的 try/Commit/catch/Rollback，避免遗漏回滚导致连接长期占用。
    /// </summary>
    Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken = default);

    Task ExecuteAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default);
}

/// <summary>
/// 工作单元默认实现。
/// <para>
/// 修复点：旧实现在连接状态异常（Broken/Closed）时直接重建连接却不释放旧连接，
/// 长时间运行会造成连接池耗尽——这是 MES/WCS 连续运行数月后突然连不上库的典型原因。
/// </para>
/// </summary>
public class UnitOfWork : IUnitOfWork
{
    private readonly IConnectionFactory _connectionFactory;
    private IDbConnection? _connection;
    private IDbTransaction? _transaction;
    private bool _disposed;
    private bool _transactionOwner;

    public UnitOfWork(IConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        Dialect = connectionFactory.Dialect;
    }

    public ISqlDialect Dialect { get; }

    public bool HasTransaction => _transaction is not null;

    public IDbConnection Connection
    {
        get
        {
            ThrowIfDisposed();

            if (_connection is null)
            {
                _connection = _connectionFactory.CreateConnection();
                Open(_connection);
                return _connection;
            }

            if (_connection.State == ConnectionState.Open) return _connection;

            // 连接已关闭或中断：先释放旧连接（归还连接池），再建立新连接
            SafeDisposeConnection(_connection);
            _connection = _connectionFactory.CreateConnection();
            Open(_connection);
            return _connection;
        }
    }

    public IDbTransaction? Transaction => _transaction;

    /// <summary>
    /// 取读专用连接：有事务时复用事务连接（保持原子性），否则开一条新连接。
    /// 详见接口上的说明——这是为了规避 MySQL「同一连接多个 DataReader」的限制。
    /// </summary>
    public (IDbConnection Connection, bool OwnsConnection) AcquireReadConnection()
    {
        ThrowIfDisposed();

        // 事务进行中：必须用事务所属的连接，否则读不到未提交的数据
        if (_transaction is not null)
            return (Connection, false);

        var connection = _connectionFactory.CreateConnection();
        Open(connection);
        return (connection, true);
    }

    private static void Open(IDbConnection connection)
    {
        if (connection.State != ConnectionState.Open) connection.Open();
    }

    public void BeginTransaction()
    {
        ThrowIfDisposed();
        if (_transaction is not null) return;

        _transaction = Connection.BeginTransaction();
        _transactionOwner = true;
    }

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (_transaction is not null) return;

        if (Connection is DbConnection dbConnection)
            _transaction = await dbConnection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        else
            _transaction = Connection.BeginTransaction();

        _transactionOwner = true;
    }

    public void Commit()
    {
        if (_transaction is null) return;

        try
        {
            _transaction.Commit();
        }
        finally
        {
            DisposeTransaction();
        }
    }

    public void Rollback()
    {
        if (_transaction is null) return;

        try
        {
            _transaction.Rollback();
        }
        catch
        {
            // 回滚失败（连接已断）不应再抛出，避免掩盖原始异常
        }
        finally
        {
            DisposeTransaction();
        }
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction is null) return;

        try
        {
            if (_transaction is DbTransaction dbTx)
                await dbTx.CommitAsync(cancellationToken).ConfigureAwait(false);
            else
                _transaction.Commit();
        }
        finally
        {
            DisposeTransaction();
        }
    }

    public async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction is null) return;

        try
        {
            if (_transaction is DbTransaction dbTx)
                await dbTx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            else
                _transaction.Rollback();
        }
        catch
        {
            // 同上
        }
        finally
        {
            DisposeTransaction();
        }
    }

    /// <summary>事务包装：异常自动回滚，成功自动提交。</summary>
    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        // 嵌套调用时复用外层事务，由最外层负责提交/回滚
        if (HasTransaction)
            return await action(cancellationToken).ConfigureAwait(false);

        await BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var result = await action(cancellationToken).ConfigureAwait(false);
            await CommitAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }
        catch
        {
            await RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public async Task ExecuteAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default)
        => await ExecuteAsync<object?>(async ct =>
        {
            await action(ct).ConfigureAwait(false);
            return null;
        }, cancellationToken).ConfigureAwait(false);

    private void DisposeTransaction()
    {
        if (_transaction is null) return;

        try
        {
            _transaction.Dispose();
        }
        catch
        {
            // 忽略释放异常
        }
        finally
        {
            _transaction = null;
            _transactionOwner = false;
        }
    }

    private static void SafeDisposeConnection(IDbConnection connection)
    {
        try
        {
            connection.Dispose();
        }
        catch
        {
            // 忽略释放异常，重点是不要泄漏
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(UnitOfWork));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        // 未提交的事务视为失败，保证释放时不残留锁
        if (_transaction is not null && _transactionOwner)
        {
            try
            {
                _transaction.Rollback();
            }
            catch
            {
                // 忽略
            }
        }

        DisposeTransaction();

        if (_connection is not null)
        {
            SafeDisposeConnection(_connection);
            _connection = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;

        if (_transaction is DbTransaction dbTx && _transactionOwner)
        {
            try
            {
                await dbTx.RollbackAsync().ConfigureAwait(false);
            }
            catch
            {
                // 忽略
            }
        }

        Dispose();

        if (_connection is DbConnection dbConnection)
            await dbConnection.DisposeAsync().ConfigureAwait(false);
    }
}
