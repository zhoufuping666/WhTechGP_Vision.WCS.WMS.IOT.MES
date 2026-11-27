namespace WhTechGP.Application.Models;

/// <summary>
/// 顶栏「大功能菜单」的投影规则：把菜单树的全部根节点收敛为
/// <b>系统管理</b> 与 <b>WCS系统</b> 两个大模块。
/// <para>
/// 之所以做「投影」而不是直接改数据库的父子关系：
/// <list type="number">
/// <item>导航层级是<b>展示</b>问题，权限、菜单 Id、角色授权都是<b>数据</b>问题。
///       投影只影响顶栏与侧栏怎么分组，不动 <c>menus.ParentId</c>，
///       因此不会牵动 <c>role_menus</c> 里按 MenuId 授权的那批记录；</item>
/// <item>数据库种子按 (Name, ParentId) 幂等，改父级会在老库上产生重复菜单行；</item>
/// <item>插件仍按原有方式贡献菜单：新增的根节点默认落进 WCS 系统，
///       入口不会「装了却看不见」，需要归到系统管理的插件只要把 ResourceKey
///       起成 <c>Menu.System.*</c> 前缀即可，无需改本类。</item>
/// </list>
/// </para>
/// </summary>
public static class MenuModuleProjection
{
    /// <summary>「系统管理」大模块的资源键（沿用宿主既有词条）。</summary>
    public const string SystemModuleResourceKey = "Menu.System";

    /// <summary>「机器视觉」大模块的资源键（WhTechGP.Plugins.Vision 视觉宿主插件）。</summary>
    public const string VisionModuleResourceKey = "Menu.Vision.Module";

    /// <summary>「WCS系统」大模块的资源键。</summary>
    public const string WcsModuleResourceKey = "Menu.Wcs.Module";

    /// <summary>「WMS仓储」大模块的资源键。</summary>
    public const string WmsModuleResourceKey = "Menu.Wms.Module";

    /// <summary>「MES生产」大模块的资源键。</summary>
    public const string MesModuleResourceKey = "Menu.Mes.Module";

    /// <summary>「IoT物联网」大模块的资源键。</summary>
    public const string IotModuleResourceKey = "Menu.Iot.Module";

    /// <summary>
    /// WhTech九大业务模块（BPM / OA / HRM / CRM / ERP / AMS / AM / FIN / PM）。
    /// <para>
    /// 命名空间段即资源键前缀：<c>Menu.Bpm</c> / <c>Menu.Oa</c> / … / <c>Menu.Pm</c>。
    /// 每个模块的菜单根都用对应前缀登记，投影时自动收敛为顶栏一个按钮，
    /// 与 WCS / WMS / MES / IoT 走的是同一条路径。
    /// </para>
    /// </summary>
    public static readonly (string ResourceKey, string Name, string NameEn,
        string Icon, int Sort, string Prefix)[] DsxModules =
    {
        ("Menu.Bpm.Module",     "流程中心", "BPM", "Sitemap",              400, "Menu.Bpm"),
        ("Menu.Oa.Module",      "OA办公",   "OA",  "OfficeBuilding",       410, "Menu.Oa"),
        ("Menu.Hrm.Module",     "HRM人力",  "HRM", "AccountGroup",         420, "Menu.Hrm"),
        ("Menu.Crm.Module",     "CRM客户",  "CRM", "AccountSupervisor",    430, "Menu.Crm"),
        ("Menu.Erp.Module",     "ERP系统",  "ERP", "PackageVariantClosed", 440, "Menu.Erp"),
        ("Menu.Ams.Module",     "AMS资产",  "AMS", "Archive",              450, "Menu.Ams"),
        ("Menu.Archive.Module", "AM档案",   "AM",  "FileDocumentMultiple", 460, "Menu.Archive"),
        ("Menu.Fin.Module",     "FIN财务",  "FIN", "Finance",              470, "Menu.Fin"),
        ("Menu.Pm.Module",      "PM项目",   "PM",  "ClipboardList",        480, "Menu.Pm"),
    };

    /// <summary>「系统管理」大模块的图标。</summary>
    public const string SystemModuleIcon = "CogOutline";

    /// <summary>「WCS系统」大模块的图标。</summary>
    public const string WcsModuleIcon = "RobotIndustrial";

    /// <summary>「WMS仓储」大模块的图标。</summary>
    public const string WmsModuleIcon = "Warehouse";

    /// <summary>「MES生产」大模块的图标。</summary>
    public const string MesModuleIcon = "Factory";

    /// <summary>「IoT物联网」大模块的图标。</summary>
    public const string IotModuleIcon = "AccessPointNetwork";

    /// <summary>
    /// 顶栏大模块定义：按顺序渲染。每个模块用一个资源键前缀识别其归属的菜单根。
    /// <para>
    /// 平台化后只保留「系统管理」一个大模块——WCS/WMS/MES/IoT 及九大业务模块的插件工程
    /// 已从解决方案移除，顶栏再投影这些模块只会得到一堆点开为空的死按钮。
    /// 保留其它模块常量与 <see cref="DsxModules"/> 仅为兼容既有引用；它们不再进入顶栏。
    /// 当将来新增真正的平台插件时，在该插件内贡献带 <c>Menu.System.*</c> 前缀的菜单根即可，无需改这里。
    /// </para>
    /// </summary>
    // 顶栏模块定义来自 appsettings.json 的 Catalog:Modules（由 PlatformCatalog 在启动时加载）。
    // 核心代码里不再写死任何具体业务模块；新增插件模块只需改配置。
    private static IReadOnlyList<PlatformCatalog.ModuleDefinition> ModuleDefinitions
        => PlatformCatalog.Modules;

    /// <summary>
    /// 归入「系统管理」的菜单根（按 <see cref="NavigationItem.ResourceKey"/> 识别，
    /// 与数据库自增 Id 解耦——老库新库的 Id 可能不同，资源键是稳定的）。
    /// </summary>
    private static readonly string[] FallbackSystemRootKeys =
    {
        "Menu.System", "Menu.Wcs.System", "Menu.Wcs.Logs", "Menu.About",
    };

    private static IReadOnlyList<string> SystemRootKeys
        => PlatformCatalog.SystemRootKeys.Count > 0
            ? PlatformCatalog.SystemRootKeys
            : FallbackSystemRootKeys;

    /// <summary>
    /// 只作「容器」的根节点：把它们的子项直接摊到所属大模块下，容器自身不出现。
    /// <para>
    /// 理由：这两个容器里装的本来就是平级的功能页（用户管理、操作日志…），
    /// 保留容器会在侧栏多出一层「点开才看得到」的空壳；
    /// 而且宿主的 <c>Menu.Logs</c>（日志查看器）与 WCS 的 <c>Menu.Wcs.Logs</c>
    /// 同名，两个「日志管理」并排出现会让用户分不清点哪个。
    /// </para>
    /// </summary>
    private static readonly string[] FallbackInlineRootKeys =
    {
        "Menu.System", "Menu.Wcs.System", "Menu.Wcs.Logs", "Menu.Vision",
    };

    private static IReadOnlyList<string> InlineRootKeys
        => PlatformCatalog.InlineRootKeys.Count > 0
            ? PlatformCatalog.InlineRootKeys
            : FallbackInlineRootKeys;

    /// <summary>该根节点是否属于「系统管理」大模块（未识别的根节点默认归 WCS 系统）。</summary>
    public static bool BelongsToSystemModule(NavigationItem root)
        => root.ResourceKey is { } key && IsSystemModuleKey(key);

    /// <summary>
    /// 取该根节点归属的大模块资源键。按 <see cref="ModuleDefinitions"/> 的前缀顺序匹配，
    /// 未识别的根节点默认归 WCS 系统（与历史行为一致，保证既有插件入口不丢）。
    /// </summary>
    public static string GetModuleResourceKey(NavigationItem root)
        => GetModuleResourceKeyByKey(root.ResourceKey);

    /// <summary>
    /// 只按资源键判定大模块归属（与 <see cref="GetModuleResourceKey"/> 同一套规则）。
    /// <para>
    /// 供菜单种子使用：种子阶段手上只有资源键（还没有 NavigationItem），
    /// 需要判断「这条种子和库里那条同名菜单是不是同一个大模块的」——
    /// 跨模块同名（WMS 与 AM档案都有「基础数据」）必须各自独立成行，
    /// 同模块同名（宿主与 WCS 的两条「系统管理」）才允许合并。
    /// </para>
    /// </summary>
    public static string GetModuleResourceKeyByKey(string? resourceKey)
    {
        var key = resourceKey;
        // 平台化后无归属菜单一律归「系统管理」；原先兜底到 WCS 会让残留的
        // 平台根（Menu.Home / Menu.About / Menu.RoleManagement 等）撑起一个空的 WCS 顶栏按钮。
        if (string.IsNullOrWhiteSpace(key)) return SystemModuleResourceKey;

        // 系统管理的根节点（含宿主 Menu.System 与 WCS 的 Menu.Wcs.System / Menu.Wcs.Logs）
        // 必须优先归入「系统管理」：否则 Menu.Wcs.System 会先被 ModuleDefinitions 里的
        // Menu.Wcs 前缀截走，落到「WCS系统」模块，导致系统管理模块只剩空壳。
        if (IsSystemModuleKey(key))
            return SystemModuleResourceKey;

        foreach (var def in ModuleDefinitions)
        {
            foreach (var prefix in def.Prefixes)
            {
                if (key.Equals(prefix, StringComparison.OrdinalIgnoreCase)
                    || key.StartsWith(prefix + ".", StringComparison.OrdinalIgnoreCase))
                {
                    return def.ResourceKey;
                }
            }
        }

        // 平台化后兜底到「系统管理」，不再凭空造出 WCS 大模块。
        return SystemModuleResourceKey;
    }

    /// <summary>该资源键是否属于「系统管理」大模块（含未识别的空键返回 false）。</summary>
    private static bool IsSystemModuleKey(string key)
        => SystemRootKeys.Any(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
           || key.StartsWith("Menu.System.", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 按资源键前缀<b>显式</b>判定大模块（不套用「未识别默认归 WCS」的兜底规则）。
    /// <para>
    /// 用途：判断一行菜单「自己知不知道属于哪个模块」。宿主的
    /// <c>Menu.Logs</c> / <c>Menu.Backup</c> / <c>Menu.ReportList</c> 这类键没有模块前缀，
    /// 只是被兜底规则划给了 WCS —— 不能据此认定它们挂错了父级，
    /// 所以菜单错挂归还只搬「带明确模块前缀」的行。
    /// </para>
    /// </summary>
    /// <returns>识别到已登记前缀返回 true，并把大模块资源键写入 <paramref name="moduleResourceKey"/>。</returns>
    public static bool TryGetModuleByPrefix(string? resourceKey, out string moduleResourceKey)
    {
        moduleResourceKey = string.Empty;
        if (string.IsNullOrWhiteSpace(resourceKey)) return false;
        var key = resourceKey!;

        // WhTech九大模块的页面键形如 Dsx.P.<命名空间>.<标识>，命名空间段即模块
        if (key.StartsWith("Dsx.P.", StringComparison.OrdinalIgnoreCase))
        {
            var parts = key.Split('.');
            if (parts.Length < 4) return false;
            moduleResourceKey = GetModuleResourceKeyByKey("Menu." + parts[2]);
            return true;
        }

        if (IsSystemModuleKey(key))
        {
            moduleResourceKey = SystemModuleResourceKey;
            return true;
        }

        foreach (var def in ModuleDefinitions)
        {
            foreach (var prefix in def.Prefixes)
            {
                if (key.Equals(prefix, StringComparison.OrdinalIgnoreCase)
                    || key.StartsWith(prefix + ".", StringComparison.OrdinalIgnoreCase))
                {
                    moduleResourceKey = def.ResourceKey;
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>顶栏大模块定义（供 MainViewModel 构建顶栏）。</summary>
    public static IReadOnlyList<(string ResourceKey, string Name, string NameEn, string Icon, int Sort)> GetModuleDefinitions()
        => ModuleDefinitions
            .Select(d => (d.ResourceKey, d.Name, d.NameEn, d.Icon, d.Sort))
            .ToList();

    /// <summary>
    /// 该根节点是否只是容器（需要把子项摊平上来，自身不显示）。
    /// <para>
    /// 必须同时满足「在容器名单里」且「确实有子项」：万一某个库把 <c>Menu.System</c>
    /// 配成了一个真正的页面（有 WpfTypeName、无子项），摊平会让这个入口凭空消失。
    /// </para>
    /// </summary>
    public static bool IsInlineContainer(NavigationItem root)
        => root.Children.Count > 0
           && root.ResourceKey is { } key
           && InlineRootKeys.Any(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
}
