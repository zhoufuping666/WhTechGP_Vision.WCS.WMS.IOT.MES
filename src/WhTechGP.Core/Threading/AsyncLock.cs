namespace WhTechGP.Core.Threading;

/// <summary>
/// 异步锁：用于串行化对共享资源的异步访问（如设备通道写、单据号生成）。
/// 相比 <c>lock</c>，它不会阻塞线程；配合 <c>using</c> 使用保证任何异常路径都能释放。
/// </summary>
public sealed class AsyncLock : IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private bool _disposed;

    /// <summary>获取锁，返回可释放的句柄。</summary>
    public async Task<Releaser> LockAsync(CancellationToken cancellationToken = default)
    {
        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new Releaser(_semaphore);
    }

    /// <summary>同步获取锁（仅在无法 await 的上下文使用，如设备握手回调）。</summary>
    public Releaser Lock(TimeSpan? timeout = null)
    {
        if (timeout is null)
        {
            _semaphore.Wait();
            return new Releaser(_semaphore);
        }

        if (!_semaphore.Wait(timeout.Value))
            throw new TimeoutException("获取异步锁超时。");

        return new Releaser(_semaphore);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _semaphore.Dispose();
    }

    public readonly struct Releaser : IDisposable
    {
        private readonly SemaphoreSlim? _semaphore;

        internal Releaser(SemaphoreSlim semaphore) => _semaphore = semaphore;

        public void Dispose() => _semaphore?.Release();
    }
}

/// <summary>
/// 频率限制器（令牌桶简化版）：防止设备异常时业务层被高频回调冲垮。
/// </summary>
public sealed class RateLimiter
{
    private readonly int _maxOperations;
    private readonly TimeSpan _window;
    private readonly Queue<DateTime> _hits = new();
    private readonly object _sync = new();

    public RateLimiter(int maxOperations, TimeSpan window)
    {
        _maxOperations = maxOperations;
        _window = window;
    }

    /// <summary>是否允许执行一次操作。</summary>
    public bool Allow()
    {
        lock (_sync)
        {
            var now = DateTime.Now;
            while (_hits.Count > 0 && now - _hits.Peek() > _window)
                _hits.Dequeue();

            if (_hits.Count >= _maxOperations) return false;

            _hits.Enqueue(now);
            return true;
        }
    }
}
