using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities.Wcs;

/// <summary>任务类型（对应「任务模板 → 任务类型」）。</summary>
[Table("wcs_task_type")]
public class WcsTaskType : WcsEntityBase
{
    /// <summary>类型编码（move / palletUp / IN / OUT …）。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>类型名称。</summary>
    public string Name { get; set; } = string.Empty;

    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }

    /// <summary>优先级（数字越小越优先）。</summary>
    public int Priority { get; set; } = 10;

    /// <summary>系统内置类型（内置类型不允许删除）。</summary>
    public bool IsBuiltIn { get; set; }

    /// <summary>卡片显示颜色（如 #E6A23C）。</summary>
    public string? ColorTag { get; set; }
}

/// <summary>执行器分组（对应「任务模板 → 执行器」左侧 JOB 分组树）。</summary>
[Table("wcs_executor_group")]
public class WcsExecutorGroup : WcsEntityBase
{
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? Icon { get; set; }

    public int Sort { get; set; }
}

/// <summary>执行器（对应「任务模板 → 执行器」右侧列表）。</summary>
[Table("wcs_executor")]
public class WcsExecutor : WcsEntityBase
{
    /// <summary>所属分组 Id。</summary>
    public long GroupId { get; set; }

    public string? GroupName { get; set; }

    /// <summary>类名（反射定位的处理器类型）。</summary>
    public string? ClassName { get; set; }

    /// <summary>方法名。</summary>
    public string? MethodName { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>执行器类型：成功回调 / 成功条件 / 执行函数 / 执行条件。</summary>
    public string? ExecutorType { get; set; }
}
