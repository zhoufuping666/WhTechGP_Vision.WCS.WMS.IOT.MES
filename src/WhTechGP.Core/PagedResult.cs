namespace WhTechGP.Core;

/// <summary>
/// 分页查询请求。MES/WCS 的列表页（工单、库存、任务、日志）数据量可达千万级，
/// 必须服务端分页，禁止全表加载。
/// </summary>
public class PagedRequest
{
    /// <summary>页码（从 1 开始）。</summary>
    public int PageIndex { get; set; } = 1;

    /// <summary>每页条数（默认 50，最大 5000 防止误操作拖垮数据库）。</summary>
    public int PageSize { get; set; } = 50;

    /// <summary>排序字段（如 <c>CreatedAt DESC</c>；由仓储做白名单校验）。</summary>
    public string? OrderBy { get; set; }

    /// <summary>关键字搜索（由各业务仓储解释）。</summary>
    public string? Keyword { get; set; }

    public int Offset => PageIndex < 1 ? 0 : (PageIndex - 1) * PageSize;

    public void Normalize()
    {
        if (PageIndex < 1) PageIndex = 1;
        if (PageSize < 1) PageSize = 50;
        if (PageSize > 5000) PageSize = 5000;
    }
}

/// <summary>分页结果。</summary>
public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = Array.Empty<T>();

    public long TotalCount { get; init; }

    public int PageIndex { get; init; }

    public int PageSize { get; init; }

    public int PageCount => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasPrevious => PageIndex > 1;

    public bool HasNext => PageIndex < PageCount;

    public static PagedResult<T> Empty(int pageIndex = 1, int pageSize = 50)
        => new() { Items = Array.Empty<T>(), TotalCount = 0, PageIndex = pageIndex, PageSize = pageSize };

    public static PagedResult<T> Create(IEnumerable<T> items, long totalCount, int pageIndex, int pageSize)
        => new()
        {
            Items = items as IReadOnlyList<T> ?? items.ToList(),
            TotalCount = totalCount,
            PageIndex = pageIndex,
            PageSize = pageSize,
        };
}

/// <summary>
/// 带过期时间的内存缓存。用于字典数据、设备配置、权限集合等高频只读数据，
/// 减少数据库往返，是 WCS 高频轮询场景的性能关键。
/// </summary>
public interface IMemoryCacheService
{
    T GetOrCreate<T>(string key, Func<T> factory, TimeSpan? slidingExpiration = null, TimeSpan? absoluteExpiration = null);

    Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, TimeSpan? slidingExpiration = null, TimeSpan? absoluteExpiration = null);

    bool TryGet<T>(string key, out T? value);

    void Set<T>(string key, T value, TimeSpan? slidingExpiration = null, TimeSpan? absoluteExpiration = null);

    void Remove(string key);

    /// <summary>按前缀批量移除（如某类字典变更后整体失效）。</summary>
    void RemoveByPrefix(string prefix);

    void Clear();

    int Count { get; }
}

/// <summary>线程安全的内存缓存实现（自带定期清理，长期运行不会无界增长）。</summary>
public sealed class MemoryCacheService : IMemoryCacheService
{
    private readonly Dictionary<string, CacheEntry> _entries = new();
    private readonly object _sync = new();
    private DateTime _lastSweep = DateTime.Now;
    private static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan DefaultExpiration = TimeSpan.FromMinutes(10);

    private sealed class CacheEntry
    {
        public object? Value;
        public DateTime CreatedAt = DateTime.Now;
        public DateTime LastAccess = DateTime.Now;
        public TimeSpan? Sliding;
        public TimeSpan? Absolute;

        public bool IsExpired(DateTime now)
            => (Absolute is not null && now - CreatedAt > Absolute)
               || (Sliding is not null && now - LastAccess > Sliding);
    }

    public int Count
    {
        get
        {
            lock (_sync) return _entries.Count;
        }
    }

    public bool TryGet<T>(string key, out T? value)
    {
        lock (_sync)
        {
            if (_entries.TryGetValue(key, out var entry) && !entry.IsExpired(DateTime.Now))
            {
                entry.LastAccess = DateTime.Now;
                value = entry.Value is T typed ? typed : default;
                return true;
            }

            if (entry is not null) _entries.Remove(key);
        }

        value = default;
        return false;
    }

    public void Set<T>(string key, T value, TimeSpan? slidingExpiration = null, TimeSpan? absoluteExpiration = null)
    {
        lock (_sync)
        {
            _entries[key] = new CacheEntry
            {
                Value = value,
                Sliding = slidingExpiration,
                Absolute = absoluteExpiration ?? (slidingExpiration is null ? DefaultExpiration : null),
            };
            SweepIfNeeded();
        }
    }

    public T GetOrCreate<T>(string key, Func<T> factory, TimeSpan? slidingExpiration = null, TimeSpan? absoluteExpiration = null)
    {
        // 以 TryGet 的命中标志为准，而非「值非 null」：null 也是合法的缓存值
        if (TryGet<T>(key, out var cached)) return cached!;

        var value = factory();
        Set(key, value, slidingExpiration, absoluteExpiration);
        return value;
    }

    public async Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, TimeSpan? slidingExpiration = null, TimeSpan? absoluteExpiration = null)
    {
        if (TryGet<T>(key, out var cached)) return cached!;

        var value = await factory().ConfigureAwait(false);
        Set(key, value, slidingExpiration, absoluteExpiration);
        return value;
    }

    public void Remove(string key)
    {
        lock (_sync) _entries.Remove(key);
    }

    public void RemoveByPrefix(string prefix)
    {
        lock (_sync)
        {
            foreach (var key in _entries.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
                _entries.Remove(key);
        }
    }

    public void Clear()
    {
        lock (_sync) _entries.Clear();
    }

    private void SweepIfNeeded()
    {
        var now = DateTime.Now;
        if (now - _lastSweep < SweepInterval) return;

        _lastSweep = now;
        foreach (var key in _entries.Where(kv => kv.Value.IsExpired(now)).Select(kv => kv.Key).ToList())
            _entries.Remove(key);
    }
}
