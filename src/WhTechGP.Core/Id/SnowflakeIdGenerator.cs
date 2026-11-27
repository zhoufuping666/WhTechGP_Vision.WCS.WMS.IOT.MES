namespace WhTechGP.Core.Id;

/// <summary>
/// 雪花算法（Snowflake）分布式 ID 生成器。
/// <para>
/// MES/WCS 常见多客户端同时开单、多工位并发上报的场景，依赖数据库自增会带来
/// 主从延迟与批量插入回写困难。雪花 ID 可在客户端生成全局唯一、趋势递增的长整型主键。
/// </para>
/// 结构：1 位符号位 | 41 位毫秒时间戳 | 10 位机器码 | 12 位序列号。
/// </summary>
public sealed class SnowflakeIdGenerator
{
    private const int MachineIdBits = 10;
    private const int SequenceBits = 12;
    private const long MaxMachineId = (1L << MachineIdBits) - 1;
    private const long SequenceMask = (1L << SequenceBits) - 1;

    private static readonly DateTime Epoch = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly long _machineId;
    private readonly object _sync = new();
    private long _lastTimestamp = -1L;
    private long _sequence;

    /// <param name="machineId">机器/工位编号（0~1023），同一部署内不可重复。</param>
    public SnowflakeIdGenerator(long machineId = 0)
    {
        if (machineId < 0 || machineId > MaxMachineId)
            throw new ArgumentOutOfRangeException(nameof(machineId), $"机器码需在 0~{MaxMachineId} 之间。");

        _machineId = machineId;
    }

    /// <summary>生成一个新的全局唯一 ID。</summary>
    public long NextId()
    {
        lock (_sync)
        {
            var timestamp = CurrentTimestamp();

            if (timestamp < _lastTimestamp)
            {
                // 时钟回拨：等待追平，避免生成重复 ID（长期运行服务器的现实问题）
                var drift = _lastTimestamp - timestamp;
                if (drift > 5_000)
                    throw new InvalidOperationException($"检测到系统时钟回拨 {drift}ms，已拒绝生成 ID。");

                SpinWait.SpinUntil(() => CurrentTimestamp() >= _lastTimestamp, (int)drift + 1);
                timestamp = CurrentTimestamp();
            }

            if (timestamp == _lastTimestamp)
            {
                _sequence = (_sequence + 1) & SequenceMask;
                if (_sequence == 0)
                {
                    // 同一毫秒序列号耗尽，等到下一毫秒
                    SpinWait.SpinUntil(() => CurrentTimestamp() > timestamp);
                    timestamp = CurrentTimestamp();
                }
            }
            else
            {
                _sequence = 0;
            }

            _lastTimestamp = timestamp;

            // timestamp 已经是「相对 Epoch 的毫秒数」（见 CurrentTimestamp），
            // 直接左移即可；旧代码再减一次 Epoch.Ticks/1ms 会得到负数（相对 0001 年的偏移被重复扣除）。
            return (timestamp << (MachineIdBits + SequenceBits))
                   | (_machineId << SequenceBits)
                   | _sequence;
        }
    }

    /// <summary>解析 ID 的生成时间（排障/分库分表归档用）。</summary>
    public static DateTime GetTimestamp(long id)
    {
        var milliseconds = id >> (MachineIdBits + SequenceBits);
        return Epoch.AddMilliseconds(milliseconds).ToLocalTime();
    }

    /// <summary>解析 ID 的机器码。</summary>
    public static long GetMachineId(long id) => (id >> SequenceBits) & MaxMachineId;

    private static long CurrentTimestamp() => (DateTime.UtcNow.Ticks - Epoch.Ticks) / TimeSpan.TicksPerMillisecond;
}

/// <summary>
/// 单据号生成器：生成 MO2026091800001、WCS20260918000123 这类可读业务编码。
/// 前缀 + 日期 + 递增流水，流水号由调用方（通常来自 <see cref="ISequenceStore"/>）持久化以保证重启不重复。
/// </summary>
public static class DocumentNumber
{
    /// <summary>
    /// 生成单据号。
    /// </summary>
    /// <param name="prefix">前缀，如 MO / WCS / INB。</param>
    /// <param name="sequence">当日流水号。</param>
    /// <param name="date">业务日期。</param>
    /// <param name="width">流水号位宽（不足左侧补零）。</param>
    /// <param name="dateFormat">日期格式。</param>
    public static string Generate(string prefix, long sequence, DateTime date, int width = 5, string dateFormat = "yyyyMMdd")
        => $"{prefix}{date.ToString(dateFormat)}{sequence.ToString().PadLeft(width, '0')}";
}

/// <summary>
/// 流水号持久化抽象：由仓储实现（数据库行锁 / UPSERT 保证并发安全）。
/// </summary>
public interface ISequenceStore
{
    /// <summary>占用并返回下一个流水号（原子操作）。</summary>
    Task<long> NextAsync(string key, DateTime businessDate, int step = 1, CancellationToken cancellationToken = default);
}
