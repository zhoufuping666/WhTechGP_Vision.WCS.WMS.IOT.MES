using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace WhTechGP.Infrastructure.Communication;

/// <summary>
/// 通道基类：统一实现状态机、自动重连（指数退避）、心跳、请求-响应匹配与异常隔离。
/// 子类只需提供「打开流 / 关闭传输」两个原语。
/// <para>
/// 长期运行的 WCS 现场，PLC/扫码枪断线是常态。把重连与超时收敛到基类，
/// 业务代码只关心「发指令、拿结果」，不再各自写半套重连逻辑。
/// </para>
/// </summary>
public abstract class ChannelBase : IChannel
{
    private readonly List<PendingRequest> _pending = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly object _sync = new();
    private CancellationTokenSource? _receiveCts;
    private Task? _receiveLoop;
    private Timer? _heartbeatTimer;
    private Timer? _staleTimer;
    private ChannelState _state = ChannelState.Closed;
    private bool _disposed;
    private bool _autoReconnecting;

    protected ChannelBase(ChannelOptions options, ILogger? logger = null)
    {
        Options = options ?? throw new ArgumentNullException(nameof(options));
        Logger = logger ?? NullLogger.Instance;
    }

    protected ILogger Logger { get; }

    public ChannelOptions Options { get; }

    public string Name => Options.Name;

    public ChannelState State
    {
        get
        {
            lock (_sync) return _state;
        }
    }

    public bool IsConnected => State == ChannelState.Connected;

    public Exception? LastError { get; private set; }

    public DateTime? LastActivityAt { get; private set; }

    public event EventHandler<byte[]>? DataReceived;
    public event EventHandler<ChannelStateChangedEventArgs>? StateChanged;
    public event EventHandler<Exception>? Error;

    #region 子类原语

    /// <summary>建立底层传输并返回可读写的流。</summary>
    protected abstract Task<Stream> OpenStreamAsync(CancellationToken cancellationToken);

    /// <summary>关闭底层传输（必须可重复调用）。</summary>
    protected abstract void CloseTransport();

    /// <summary>通道的可读描述（日志用）。</summary>
    protected abstract string DescribeTarget();

    #endregion

    #region 连接管理

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (IsConnected) return;

        ChangeState(ChannelState.Connecting);

        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(Options.ConnectTimeout);

            var stream = await OpenStreamAsync(timeoutCts.Token).ConfigureAwait(false);

            _receiveCts = new CancellationTokenSource();
            _receiveLoop = Task.Run(() => ReceiveLoopAsync(stream, _receiveCts.Token));

            LastError = null;
            LastActivityAt = DateTime.Now;
            ChangeState(ChannelState.Connected, $"已连接 {DescribeTarget()}");
            StartHeartbeat();
        }
        catch (Exception ex)
        {
            LastError = ex;
            ChangeState(ChannelState.Faulted, ex.Message);
            RaiseError(ex);

            if (Options.AutoReconnect && !_disposed)
                _ = Task.Run(() => AutoReconnectAsync(cancellationToken));
            else
                throw;
        }
    }

    public async Task DisconnectAsync()
    {
        StopHeartbeat();

        try
        {
            _receiveCts?.Cancel();
            if (_receiveLoop is not null)
                await _receiveLoop.ConfigureAwait(false);
        }
        catch
        {
            // 接收循环退出异常忽略
        }
        finally
        {
            _receiveCts?.Dispose();
            _receiveCts = null;
            _receiveLoop = null;
        }

        CloseTransport();
        CancelPendingRequests(new ChannelException("通道已断开。"));
        ChangeState(ChannelState.Closed, "已断开连接");
    }

    private async Task AutoReconnectAsync(CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            if (_autoReconnecting) return;
            _autoReconnecting = true;
        }

        try
        {
            var delay = Options.ReconnectInterval;

            while (!_disposed && !cancellationToken.IsCancellationRequested && Options.AutoReconnect)
            {
                ChangeState(ChannelState.Reconnecting, $"将在 {delay.TotalSeconds:0}s 后重连");
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);

                try
                {
                    using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    timeoutCts.CancelAfter(Options.ConnectTimeout);

                    var stream = await OpenStreamAsync(timeoutCts.Token).ConfigureAwait(false);

                    _receiveCts = new CancellationTokenSource();
                    _receiveLoop = Task.Run(() => ReceiveLoopAsync(stream, _receiveCts.Token));

                    LastError = null;
                    LastActivityAt = DateTime.Now;
                    ChangeState(ChannelState.Connected, $"重连成功 {DescribeTarget()}");
                    StartHeartbeat();
                    return;
                }
                catch (Exception ex)
                {
                    LastError = ex;
                    RaiseError(ex);

                    // 指数退避，避免设备未恢复时高频重连打满 CPU/网络
                    delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, Options.MaxReconnectInterval.Ticks));
                }
            }
        }
        finally
        {
            lock (_sync) _autoReconnecting = false;
        }
    }

    #endregion

    #region 收发

    public async Task<int> SendAsync(byte[] data, CancellationToken cancellationToken = default)
    {
        if (data is null || data.Length == 0) return 0;

        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var stream = CurrentStream;
            if (stream is null) throw new ChannelException("通道未连接，无法发送数据。");

            await stream.WriteAsync(data, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);

            LastActivityAt = DateTime.Now;
            return data.Length;
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async Task<byte[]> RequestAsync(
        byte[] request,
        Func<byte[], bool> isComplete,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(isComplete);

        var waiter = new PendingRequest(isComplete);

        lock (_sync)
        {
            _pending.Add(waiter);
        }

        try
        {
            await SendAsync(request, cancellationToken).ConfigureAwait(false);

            var effectiveTimeout = timeout ?? Options.ReceiveTimeout;
            using var timeoutCts = new CancellationTokenSource(effectiveTimeout);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            var completed = await waiter.Task.WaitAsync(linked.Token).ConfigureAwait(false);
            if (completed is null) throw new TimeoutException($"通道 {Name} 在 {effectiveTimeout.TotalSeconds:0}s 内未收到完整响应。");

            LastActivityAt = DateTime.Now;
            return completed;
        }
        finally
        {
            lock (_sync)
            {
                _pending.Remove(waiter);
            }
        }
    }

    private async Task ReceiveLoopAsync(Stream stream, CancellationToken cancellationToken)
    {
        var buffer = new byte[Options.BufferSize];

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (read <= 0) break;

                var chunk = new byte[read];
                Buffer.BlockCopy(buffer, 0, chunk, 0, read);

                LastActivityAt = DateTime.Now;
                Dispatch(chunk);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LastError = ex;
            RaiseError(ex);
        }
        finally
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                // 非主动断开：视为掉线
                ChangeState(ChannelState.Faulted, "连接中断");
                CancelPendingRequests(new ChannelException("连接中断，请求已取消。", LastError));

                if (Options.AutoReconnect && !_disposed)
                    _ = Task.Run(() => AutoReconnectAsync(CancellationToken.None));
            }
        }
    }

    private void Dispatch(byte[] chunk)
    {
        lock (_sync)
        {
            for (var i = _pending.Count - 1; i >= 0; i--)
            {
                var waiter = _pending[i];
                if (waiter.TryComplete(chunk))
                    _pending.RemoveAt(i);
            }
        }

        try
        {
            DataReceived?.Invoke(this, chunk);
        }
        catch (Exception ex)
        {
            RaiseError(ex);
        }
    }

    private void CancelPendingRequests(Exception exception)
    {
        lock (_sync)
        {
            foreach (var waiter in _pending)
                waiter.TrySetException(exception);

            _pending.Clear();
        }
    }

    private Stream? CurrentStream { get; set; }

    /// <summary>由子类在 <see cref="OpenStreamAsync"/> 中赋值。</summary>
    protected void SetStream(Stream? stream) => CurrentStream = stream;

    #endregion

    #region 状态与心跳

    private void ChangeState(ChannelState newState, string? message = null)
    {
        ChannelState oldState;

        lock (_sync)
        {
            if (_state == newState) return;
            oldState = _state;
            _state = newState;
        }

        Logger.LogInformation("通道 {Name} 状态变化：{Old} -> {New} {Message}", Name, oldState, newState, message);
        StateChanged?.Invoke(this, new ChannelStateChangedEventArgs(oldState, newState, message));
    }

    private void RaiseError(Exception exception)
    {
        try
        {
            Error?.Invoke(this, exception);
        }
        catch
        {
            // 事件处理异常不应影响通道
        }
    }

    private void StartHeartbeat()
    {
        if (Options.HeartbeatInterval is null || Options.HeartbeatBytes is null || Options.HeartbeatBytes.Length == 0)
            return;

        StopHeartbeat();
        _heartbeatTimer = new Timer(_ =>
        {
            try
            {
                if (!IsConnected) return;
                SendAsync(Options.HeartbeatBytes!).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                RaiseError(ex);
            }
        }, null, Options.HeartbeatInterval.Value, Options.HeartbeatInterval.Value);

        // 清理超时未匹配到的等待项，防止长期运行内存增长
        _staleTimer ??= new Timer(_ => RemoveStaleRequests(), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
    }

    private void StopHeartbeat()
    {
        _heartbeatTimer?.Dispose();
        _heartbeatTimer = null;
    }

    private void RemoveStaleRequests()
    {
        var expire = DateTime.Now - TimeSpan.FromMinutes(2);

        lock (_sync)
        {
            for (var i = _pending.Count - 1; i >= 0; i--)
            {
                if (_pending[i].CreatedAt < expire)
                {
                    _pending[i].TrySetException(new TimeoutException("请求超时未收到响应，已清理。"));
                    _pending.RemoveAt(i);
                }
            }
        }
    }

    #endregion

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;

        await DisconnectAsync().ConfigureAwait(false);

        _staleTimer?.Dispose();
        _staleTimer = null;
        _sendLock.Dispose();
    }

    private sealed class PendingRequest
    {
        private readonly Func<byte[], bool> _isComplete;
        private readonly List<byte> _buffer = new();
        private readonly TaskCompletionSource<byte[]?> _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public PendingRequest(Func<byte[], bool> isComplete) => _isComplete = isComplete;

        public DateTime CreatedAt { get; } = DateTime.Now;

        public Task<byte[]?> Task => _tcs.Task;

        /// <summary>追加数据并判断是否构成完整响应。</summary>
        public bool TryComplete(byte[] chunk)
        {
            if (_tcs.Task.IsCompleted) return true;

            _buffer.AddRange(chunk);

            try
            {
                if (!_isComplete(_buffer.ToArray())) return false;
            }
            catch
            {
                // 判定函数异常按不完整处理，等待超时兜底
                return false;
            }

            _tcs.TrySetResult(_buffer.ToArray());
            return true;
        }

        public void TrySetException(Exception exception)
        {
            if (_tcs.Task.IsCompleted) return;

            if (exception is TimeoutException)
                _tcs.TrySetResult(null);
            else
                _tcs.TrySetException(exception);
        }
    }
}
