using System.Collections.Concurrent;

namespace WhTechGP.Core.Messaging;

/// <summary>
/// 事件总线订阅句柄（实现 <see cref="IDisposable"/>，取消订阅即释放引用）。
/// </summary>
public interface ISubscription : IDisposable
{
    /// <summary>订阅是否仍然有效（弱引用订阅在目标被回收后自动失效）。</summary>
    bool IsAlive { get; }
}

/// <summary>
/// 进程内事件总线：用于模块/插件解耦通信（领域事件、设备数据到达、任务状态变更、UI 通知等）。
/// <para>
/// 关键设计：
/// 1）发布时快照订阅列表，允许处理函数内部增删订阅，避免遍历中集合被修改；
/// 2）单个处理函数抛异常被隔离捕获，不影响其他订阅者（MES/WCS 长期运行的硬性要求）；
/// 3）提供弱引用订阅 <see cref="SubscribeWeak{T}"/>，防止插件/ViewModel 忘记退订导致的内存泄漏与程序集无法卸载。
/// </para>
/// </summary>
public interface IEventBus
{
    /// <summary>强引用订阅（调用方需持有并处理返回的 <see cref="ISubscription"/>）。</summary>
    ISubscription Subscribe<T>(Action<T> handler);

    /// <summary>
    /// 弱引用订阅：仅弱引用 <paramref name="target"/>，目标被 GC 后自动移除。
    /// 适合插件与 ViewModel 这类生命周期不受控的订阅者。
    /// </summary>
    ISubscription SubscribeWeak<T>(object target, Action<T> handler);

    /// <summary>异步处理器订阅。</summary>
    ISubscription Subscribe<T>(Func<T, Task> asyncHandler);

    /// <summary>发布事件（同步处理器按订阅顺序执行）。</summary>
    void Publish<T>(T message);

    /// <summary>发布事件并等待全部异步处理器完成。</summary>
    Task PublishAsync<T>(T message);

    /// <summary>移除某订阅目标（插件卸载时调用）的全部订阅。</summary>
    void UnsubscribeTarget(object target);

    /// <summary>清空全部订阅（仅测试/插件域卸载场景使用）。</summary>
    void Clear();

    /// <summary>当前订阅数量（诊断用）。</summary>
    int SubscriberCount { get; }
}

public sealed class EventBus : IEventBus
{
    private readonly ConcurrentDictionary<Type, List<Subscription>> _subscriptions = new();
    private readonly object _sync = new();
    private Action<Exception, object?>? _errorHandler;

    /// <summary>注册处理函数异常回调（默认静默，建议接入日志）。</summary>
    public void OnError(Action<Exception, object?> handler) => _errorHandler = handler;

    public int SubscriberCount => _subscriptions.Values.Sum(l =>
    {
        lock (_sync) return l.Count;
    });

    public ISubscription Subscribe<T>(Action<T> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return Add(typeof(T), new Subscription(null, m => handler((T)m!), null));
    }

    public ISubscription SubscribeWeak<T>(object target, Action<T> handler)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(handler);

        var weak = new WeakReference<object>(target);
        return Add(typeof(T), new Subscription(weak, m =>
        {
            if (!weak.TryGetTarget(out _)) return;
            handler((T)m!);
        }, target));
    }

    public ISubscription Subscribe<T>(Func<T, Task> asyncHandler)
    {
        ArgumentNullException.ThrowIfNull(asyncHandler);
        return Add(typeof(T), new Subscription(null, null, null) { AsyncHandler = m => asyncHandler((T)m!) });
    }

    private ISubscription Add(Type messageType, Subscription subscription)
    {
        var list = _subscriptions.GetOrAdd(messageType, _ => new List<Subscription>());
        lock (_sync)
        {
            list.Add(subscription);
        }

        subscription.Owner = this;
        subscription.MessageType = messageType;
        return subscription;
    }

    public void Publish<T>(T message)
    {
        if (message is null) return;

        foreach (var subscription in Snapshot(typeof(T)))
        {
            try
            {
                subscription.SyncHandler?.Invoke(message);
            }
            catch (Exception ex)
            {
                _errorHandler?.Invoke(ex, message);
            }
        }
    }

    public async Task PublishAsync<T>(T message)
    {
        if (message is null) return;

        var snapshot = Snapshot(typeof(T));

        // 同步处理器
        foreach (var subscription in snapshot.Where(s => s.SyncHandler is not null))
        {
            try
            {
                subscription.SyncHandler!.Invoke(message);
            }
            catch (Exception ex)
            {
                _errorHandler?.Invoke(ex, message);
            }
        }

        // 异步处理器串行等待，保证顺序可预期
        foreach (var subscription in snapshot.Where(s => s.AsyncHandler is not null))
        {
            try
            {
                await subscription.AsyncHandler!(message).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _errorHandler?.Invoke(ex, message);
            }
        }
    }

    private List<Subscription> Snapshot(Type messageType)
    {
        if (!_subscriptions.TryGetValue(messageType, out var list))
            return new List<Subscription>();

        List<Subscription> snapshot;
        lock (_sync)
        {
            snapshot = new List<Subscription>(list);
        }

        // 清理已失效的弱引用订阅（发布时顺带 GC 回收，成本极低）
        var dead = snapshot.Where(s => !s.IsAlive).ToList();
        if (dead.Count > 0)
        {
            lock (_sync)
            {
                foreach (var d in dead) list.Remove(d);
            }

            snapshot = snapshot.Where(s => s.IsAlive).ToList();
        }

        return snapshot;
    }

    public void UnsubscribeTarget(object target)
    {
        foreach (var list in _subscriptions.Values)
        {
            lock (_sync)
            {
                list.RemoveAll(s => ReferenceEquals(s.Target, target));
            }
        }
    }

    public void Clear()
    {
        foreach (var list in _subscriptions.Values)
        {
            lock (_sync)
            {
                list.Clear();
            }
        }
    }

    private sealed class Subscription : ISubscription
    {
        private readonly WeakReference<object>? _weakTarget;

        public Subscription(WeakReference<object>? weakTarget, Action<object>? syncHandler, object? target)
        {
            _weakTarget = weakTarget;
            SyncHandler = syncHandler;
            Target = target;
        }

        public Action<object>? SyncHandler { get; init; }

        public Func<object, Task>? AsyncHandler { get; set; }

        public object? Target { get; init; }

        internal EventBus? Owner { get; set; }

        internal Type? MessageType { get; set; }

        public bool IsAlive => _weakTarget is null || _weakTarget.TryGetTarget(out _);

        public void Dispose()
        {
            if (Owner is null || MessageType is null) return;

            if (Owner._subscriptions.TryGetValue(MessageType, out var list))
            {
                lock (Owner._sync)
                {
                    list.Remove(this);
                }
            }
        }
    }
}
