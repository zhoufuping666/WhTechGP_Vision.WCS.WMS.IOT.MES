namespace WhTechGP.Core.Timing;

/// <summary>
/// 时钟抽象。业务代码一律通过它取时间，便于单元测试（冻结时间）与 MES/WCS 中的
/// 「业务日期」「班次时间」等场景替换为自定义实现。
/// </summary>
public interface IClock
{
    DateTime Now { get; }
    DateTime UtcNow { get; }
    DateTime Today { get; }

    /// <summary>高精度计时（性能统计用）。</summary>
    long GetTimestamp();

    /// <summary>把 tick 转换为时间间隔。</summary>
    TimeSpan GetElapsed(long startTimestamp);
}

public sealed class SystemClock : IClock
{
    public static readonly SystemClock Instance = new();

    public DateTime Now => DateTime.Now;

    public DateTime UtcNow => DateTime.UtcNow;

    public DateTime Today => DateTime.Today;

    public long GetTimestamp() => System.Diagnostics.Stopwatch.GetTimestamp();

    public TimeSpan GetElapsed(long startTimestamp)
        => TimeSpan.FromTicks((long)((System.Diagnostics.Stopwatch.GetTimestamp() - startTimestamp)
                                     * (10_000_000.0 / System.Diagnostics.Stopwatch.Frequency)));
}

/// <summary>可手动推进的时钟（单元测试/演示用）。</summary>
public sealed class ManualClock : IClock
{
    private DateTime _now;

    public ManualClock(DateTime? start = null) => _now = start ?? new DateTime(2026, 1, 1);

    public DateTime Now { get => _now; set => _now = value; }

    public DateTime UtcNow => _now.ToUniversalTime();

    public DateTime Today => _now.Date;

    public long GetTimestamp() => _now.Ticks;

    public TimeSpan GetElapsed(long startTimestamp) => TimeSpan.FromTicks(_now.Ticks - startTimestamp);

    public void Advance(TimeSpan delta) => _now += delta;
}
