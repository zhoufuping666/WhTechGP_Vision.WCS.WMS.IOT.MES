namespace WhTechGP.Plugins.Wcs.Common;

/// <summary>
/// WCS 业务状态的统一解释：把库里的数字/英文枚举翻译成资源键。
/// <para>
/// 集中在一处的价值：任务状态 0/1/2/3/4 在「WCS任务」「历史任务」「设备回传」三个页面都会出现，
/// 若各写各的映射，「3」在一处叫「异常」另一处叫「失败」，现场排查时会出现理解偏差。
/// </para>
/// </summary>
public static class WcsStatus
{
    /// <summary>任务状态（<c>WcsTask.TaskStatus</c>）：0 待执行 1 执行中 2 已完成 3 异常 4 已取消。</summary>
    public static string TaskStatusKey(int status) => status switch
    {
        0 => WcsKeys.Value.Pending,
        1 => WcsKeys.Value.Executing,
        2 => WcsKeys.Value.Completed,
        3 => WcsKeys.Value.Exception,
        4 => WcsKeys.Value.Cancelled,
        _ => WcsKeys.Value.None,
    };

    /// <summary>库位库存状态：0 无库存 1 有库存。</summary>
    public static string StockStatusKey(int status) => status == 1 ? WcsKeys.Value.Has : WcsKeys.Value.None;

    /// <summary>库位任务状态：0 无任务 1 有任务。</summary>
    public static string TaskStatusKeyOfLocation(int status) => status == 1 ? WcsKeys.Value.Has : WcsKeys.Value.None;

    /// <summary>布尔状态。</summary>
    public static string BoolKey(bool value) => value ? WcsKeys.Value.Yes : WcsKeys.Value.No;

    /// <summary>设备运行状态文本（库里存中文，这里归一成资源键）。</summary>
    public static string DeviceRunStatusKey(string? status) => status switch
    {
        "空闲" => WcsKeys.Value.Idle,
        "运行" or "运行中" => WcsKeys.Value.Running,
        "故障" => WcsKeys.Value.Fault,
        "维护中" => WcsKeys.Value.Maintenance,
        _ => WcsKeys.Value.None,
    };

    /// <summary>提升机运行方向。</summary>
    public static string RunDirectionKey(string? direction) => direction switch
    {
        "上行" => WcsKeys.Value.Up,
        "下行" => WcsKeys.Value.Down,
        "停止" => WcsKeys.Value.Stop,
        _ => WcsKeys.Value.None,
    };

    /// <summary>负载状态。</summary>
    public static string LoadStatusKey(string? load) => load switch
    {
        "满载" or "Full" => WcsKeys.Value.Full,
        "空载" or "Empty" => WcsKeys.Value.Empty,
        _ => WcsKeys.Value.None,
    };

    /// <summary>托盘状态：0 在库 1 出库 2 锁定。</summary>
    public static string PalletStatusKey(int status) => status switch
    {
        0 => WcsKeys.Value.InStock,
        1 => WcsKeys.Value.OutStock,
        2 => WcsKeys.Value.Locked,
        _ => WcsKeys.Value.None,
    };

    /// <summary>使用频率 a/b/c → ABC 分类资源键。</summary>
    public static string FrequencyKey(string? frequency) => frequency?.Trim().ToLowerInvariant() switch
    {
        "a" => WcsKeys.Value.FrequencyA,
        "b" => WcsKeys.Value.FrequencyB,
        "c" => WcsKeys.Value.FrequencyC,
        _ => WcsKeys.Value.None,
    };

    /// <summary>发送/操作状态：0 失败 1 成功。</summary>
    public static string SuccessKey(int status) => status == 1 ? WcsKeys.Value.Success : WcsKeys.Value.Failed;

    /// <summary>库位/站台/设备是否禁用。</summary>
    public static string EnabledKey(bool enabled) => enabled ? WcsKeys.Value.Disabled : WcsKeys.Value.Enabled;

    /// <summary>是否为系统内置（内置项不允许删除）。</summary>
    public static string BuiltInKey(bool builtIn) => builtIn ? WcsKeys.Value.BuiltIn : WcsKeys.Value.Custom;

    /// <summary>设备属性读写方向。</summary>
    public static string DirectionKey(string? direction) => direction?.ToUpperInvariant() switch
    {
        "R" or "READ" or "只读" => WcsKeys.Value.ReadOnly,
        "W" or "WRITE" or "只写" => WcsKeys.Value.WriteOnly,
        "RW" or "READWRITE" or "读写" => WcsKeys.Value.ReadWrite,
        _ => WcsKeys.Value.ReadWrite,
    };

    /// <summary>巷道分配方式。</summary>
    public static string AisleAssignKey(string? assign) => assign switch
    {
        "1" or "手动" or "Manual" => WcsKeys.Value.Manual,
        _ => WcsKeys.Value.Auto,
    };
}
