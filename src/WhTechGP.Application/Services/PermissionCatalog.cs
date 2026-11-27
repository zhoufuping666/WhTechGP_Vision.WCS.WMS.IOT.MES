namespace WhTechGP.Application.Services;

/// <summary>
/// 权限码定义。权限分配界面靠它渲染出可选列表，
/// 否则管理员只能手写 <c>wcs.task.forceComplete</c> 这种字符串，既难用又易错。
/// </summary>
public sealed class PermissionDefinition
{
    /// <summary>权限码，形如 <c>wcs.task.forceComplete</c>。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>分组（用于界面折叠，如「仓储 / 设备 / 系统」）。</summary>
    public string Group { get; set; } = "General";

    public string? Description { get; set; }

    public string? DescriptionEn { get; set; }

    /// <summary>是否为高风险操作（界面上标红提示）。</summary>
    public bool IsDangerous { get; set; }

    /// <summary>所属插件 Id（内置为 null）。</summary>
    public string? PluginId { get; set; }
}

/// <summary>
/// 权限码目录：宿主内置权限码 + 插件注册权限码的汇总处。
/// <para>
/// 插件在 <c>InitializeAsync</c> 中调用 <see cref="Register"/> 声明自己的权限码，
/// 「角色管理」页面即可自动列出并允许勾选——不需要改任何平台代码。
/// </para>
/// </summary>
public interface IPermissionCatalog
{
    IReadOnlyList<PermissionDefinition> All { get; }

    void Register(PermissionDefinition definition);

    void RegisterRange(IEnumerable<PermissionDefinition> definitions);

    PermissionDefinition? Find(string code);

    /// <summary>按分组返回（组名已排序）。</summary>
    IReadOnlyList<IGrouping<string, PermissionDefinition>> ByGroup();
}

public sealed class PermissionCatalog : IPermissionCatalog
{
    private readonly List<PermissionDefinition> _items = new()
    {
        // —— 系统管理 ——
        new PermissionDefinition { Code = "system.viewDashboard", Group = "System", Description = "查看系统监控", DescriptionEn = "View system dashboard" },
        new PermissionDefinition { Code = "system.manageUsers", Group = "System", Description = "用户与角色管理", DescriptionEn = "Manage users and roles" },
        new PermissionDefinition { Code = "system.managePlugins", Group = "System", Description = "插件启停管理", DescriptionEn = "Manage plugins" },
        new PermissionDefinition { Code = "system.manageSettings", Group = "System", Description = "修改运行配置", DescriptionEn = "Modify runtime settings" },
        new PermissionDefinition { Code = "system.viewLogs", Group = "System", Description = "查看系统日志", DescriptionEn = "View system logs" },
        new PermissionDefinition { Code = "system.purgeLogs", Group = "System", Description = "清理历史日志", DescriptionEn = "Purge historical logs", IsDangerous = true },

        // —— 数据 ——
        new PermissionDefinition { Code = "data.backup", Group = "Data", Description = "执行数据库备份", DescriptionEn = "Run database backup" },
        new PermissionDefinition { Code = "data.restore", Group = "Data", Description = "执行数据库恢复", DescriptionEn = "Run database restore", IsDangerous = true },
        new PermissionDefinition { Code = "data.export", Group = "Data", Description = "导出业务数据", DescriptionEn = "Export business data" },

        // —— 报表 ——
        new PermissionDefinition { Code = "report.view", Group = "Report", Description = "查看报表", DescriptionEn = "View reports" },
        new PermissionDefinition { Code = "report.design", Group = "Report", Description = "设计报表模板", DescriptionEn = "Design report templates" },
    };

    public IReadOnlyList<PermissionDefinition> All
    {
        get
        {
            lock (_items) return _items.ToList();
        }
    }

    public void Register(PermissionDefinition definition)
    {
        if (definition is null || string.IsNullOrWhiteSpace(definition.Code)) return;

        lock (_items)
        {
            var index = _items.FindIndex(x => string.Equals(x.Code, definition.Code, StringComparison.OrdinalIgnoreCase));
            if (index >= 0) _items[index] = definition;
            else _items.Add(definition);
        }
    }

    public void RegisterRange(IEnumerable<PermissionDefinition> definitions)
    {
        if (definitions is null) return;

        foreach (var d in definitions) Register(d);
    }

    public PermissionDefinition? Find(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;

        lock (_items)
            return _items.FirstOrDefault(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));
    }

    public IReadOnlyList<IGrouping<string, PermissionDefinition>> ByGroup()
    {
        lock (_items)
            return _items
                .OrderBy(x => x.Group, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
                .GroupBy(x => x.Group)
                .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();
    }
}
