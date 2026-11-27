using System.Data;
using System.Data.Common;
using Dapper;
using WhTechGP.Application.Models;
using WhTechGP.Infrastructure.Data;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>
/// 数据库初始化服务：建库 → 建表 → 加列迁移 → 种子数据。
/// <para>
/// 关键约束：所有 DDL / DML 必须由 <see cref="ISqlDialect"/> 生成。
/// 平台要同时服务 MES（多为 SQL Server）、WCS 现场机（多为 SQLite）与云端（MySQL），
/// 任何硬编码的 <c>LIMIT</c>、<c>LAST_INSERT_ID</c>、反引号都会让另一种数据库直接崩在启动阶段。
/// </para>
/// </summary>
public interface IDbInitializer
{
    Task InitializeAsync();
}

public partial class DbInitializer : IDbInitializer
{
    /// <summary>进程内初始化互斥锁（见 <see cref="InitializeAsync"/>）。</summary>
    private static readonly SemaphoreSlim InitGate = new(1, 1);

    private readonly IConnectionFactory _connectionFactory;
    private readonly ILogger<DbInitializer>? _logger;

    public DbInitializer(IConnectionFactory connectionFactory, ILogger<DbInitializer>? logger = null)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    private ISqlDialect D => _connectionFactory.Dialect;

    /// <summary>SQL Server 的 TOP 必须紧跟 SELECT，其余方言用尾部 LIMIT。</summary>
    private string Top1 => D.Provider == DatabaseProvider.SqlServer ? "TOP (1) " : string.Empty;

    private string Limit1 => D.Provider == DatabaseProvider.SqlServer ? string.Empty : " " + D.Limit(1);

    public async Task InitializeAsync()
    {
        // 进程内串行：启动阶段可能有多个调用方（宿主启动、自检、后台任务）同时触发初始化。
        // Ensure* 是「先查后插」，并发下会插入重复种子数据并撞唯一索引。
        await InitGate.WaitAsync();
        try
        {
            await EnsureDatabaseAsync();

            using var conn = _connectionFactory.CreateConnection();
            conn.Open();

            await CreateTablesAsync(conn);
            await MigrateAsync(conn);
            await SeedAsync(conn);
        }
        finally
        {
            InitGate.Release();
        }
    }

    // ---------------------------------------------------------------- 建库

    private async Task EnsureDatabaseAsync()
    {
        // SQLite 是文件库，连接串里的 Data Source 就是库本身，无需建库
        if (D.Provider == DatabaseProvider.Sqlite) return;

        var database = ResolveDatabaseName();
        if (string.IsNullOrWhiteSpace(database)) return;

        var createSql = D.CreateDatabaseSql(database);
        if (createSql is null) return;

        try
        {
            var builder = new DbConnectionStringBuilder { ConnectionString = _connectionFactory.ConnectionString };

            // 去掉「库名」这一段，连到服务器本身再建库
            switch (D.Provider)
            {
                case DatabaseProvider.MySql:
                    builder.Remove("database");
                    builder.Remove("Initial Catalog");
                    break;
                case DatabaseProvider.SqlServer:
                    builder.Remove("Initial Catalog");
                    builder.Remove("Database");
                    break;
            }

            using var conn = D.CreateConnection(builder.ConnectionString);
            if (conn is DbConnection db) await db.OpenAsync();
            else conn.Open();

            await conn.ExecuteAsync(createSql);
        }
        catch (Exception ex)
        {
            // 建库失败不阻断启动：可能是账号无建库权限，但库已经存在
            _logger?.LogDebug(ex, "自动建库跳过（{Database}）", database);
        }
    }

    private string ResolveDatabaseName()
    {
        try
        {
            var builder = new DbConnectionStringBuilder { ConnectionString = _connectionFactory.ConnectionString };

            return D.Provider switch
            {
                DatabaseProvider.MySql when builder.TryGetValue("database", out var v) => v?.ToString() ?? string.Empty,
                DatabaseProvider.SqlServer when builder.TryGetValue("Initial Catalog", out var v) => v?.ToString() ?? string.Empty,
                DatabaseProvider.SqlServer when builder.TryGetValue("Database", out var v) => v?.ToString() ?? string.Empty,
                _ => string.Empty,
            };
        }
        catch
        {
            return string.Empty;
        }
    }

    // ---------------------------------------------------------------- 建表

    private async Task CreateTablesAsync(IDbConnection conn)
    {
        var q = (Func<string, string>)D.Quote;

        await CreateTableAsync(conn, "users", $@"
            {D.AutoIncrementColumn("Id")},
            {q("UserName")} {Text(64)} NOT NULL UNIQUE,
            {q("DisplayName")} {Text(128)} NOT NULL,
            {q("PasswordHash")} {Text(256)} NOT NULL,
            {q("Email")} {Text(256)} NULL,
            {q("IsEnabled")} {Bool()} NOT NULL DEFAULT {True()},
            {q("Avatar")} {Text(256)} NULL,
            {q("CreatedAt")} {DateTimeType()} NOT NULL,
            {q("MenuOverride")} {Bool()} NOT NULL DEFAULT {False()}");

        await CreateTableAsync(conn, "roles", $@"
            {D.AutoIncrementColumn("Id")},
            {q("RoleCode")} {Text(64)} NOT NULL UNIQUE,
            {q("RoleName")} {Text(128)} NOT NULL,
            {q("Description")} {Text(512)} NULL");

        await CreateTableAsync(conn, "menus", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ParentId")} {BigInt()} NOT NULL DEFAULT 0,
            {q("Name")} {Text(128)} NOT NULL,
            {q("NameEn")} {Text(128)} NOT NULL DEFAULT '',
            {q("ResourceKey")} {Text(128)} NULL,
            {q("WpfTypeName")} {Text(256)} NULL,
            {q("Icon")} {Text(128)} NULL,
            {q("Sort")} INT NOT NULL DEFAULT 0,
            {q("IsVisible")} {Bool()} NOT NULL DEFAULT {True()},
            {q("IsPlugin")} {Bool()} NOT NULL DEFAULT {False()}");

        await CreateTableAsync(conn, "user_roles", $@"
            {D.AutoIncrementColumn("Id")},
            {q("UserId")} {BigInt()} NOT NULL,
            {q("RoleId")} {BigInt()} NOT NULL");

        await CreateTableAsync(conn, "role_menus", $@"
            {D.AutoIncrementColumn("Id")},
            {q("RoleId")} {BigInt()} NOT NULL,
            {q("MenuId")} {BigInt()} NOT NULL");

        await CreateTableAsync(conn, "user_menus", $@"
            {D.AutoIncrementColumn("Id")},
            {q("UserId")} {BigInt()} NOT NULL,
            {q("MenuId")} {BigInt()} NOT NULL");

        await CreateTableAsync(conn, "logs", $@"
            {D.AutoIncrementColumn("Id")},
            {q("Level")} {Text(16)} NOT NULL DEFAULT 'Info',
            {q("Message")} {LongText()} NOT NULL,
            {q("ExceptionText")} {LongText()} NULL,
            {q("Source")} {Text(256)} NULL,
            {q("UserId")} {BigInt()} NULL,
            {q("UserName")} {Text(64)} NULL,
            {q("CreatedAt")} {DateTimeType()} NOT NULL");

        await CreateTableAsync(conn, "backup_settings", $@"
            {D.AutoIncrementColumn("Id")},
            {q("AutoBackup")} {Bool()} NOT NULL DEFAULT {False()},
            {q("BackupTime")} {Text(5)} NOT NULL DEFAULT '02:00',
            {q("RetentionDays")} INT NOT NULL DEFAULT 30,
            {q("BackupDirectory")} {Text(512)} NULL,
            {q("LastBackupTime")} {DateTimeType()} NULL,
            {q("LastBackupFile")} {Text(1024)} NULL");

        // 角色操作权限码表。历史版本由 PlatformRepository.EnsurePlatformTablesAsync 隐式建，
        // 一旦宿主启动顺序变化（例如 AppHost.StartAsync 晚于 DbInitializer），admin 的「*」权限就会
        // 静默丢失。这里改由 DbInitializer 自建，消除跨组件隐式依赖；与 PlatformRepository 建表幂等（先查后建）。
        await CreateTableAsync(conn, "role_permissions", $@"
            {D.AutoIncrementColumn("Id")},
            {q("RoleId")} {BigInt()} NOT NULL,
            {q("PermissionCode")} {Text(128)} NOT NULL,
            {q("Description")} {Text(256)} NULL");

        // 视觉运行记录（机器视觉插件每个流程周期的统计落库，VisionBridge 写入、统计看板读取）
        await CreateTableAsync(conn, "vision_run_records", $@"
            {D.AutoIncrementColumn("Id")},
            {q("ProjectId")} INT NOT NULL DEFAULT -1,
            {q("ProjectName")} {Text(128)} NOT NULL DEFAULT '',
            {q("StartedAt")} {DateTimeType()} NOT NULL,
            {q("ElapsedMs")} {BigInt()} NOT NULL DEFAULT 0,
            {q("IsOk")} {Bool()} NOT NULL DEFAULT {True()},
            {q("ModuleCount")} INT NOT NULL DEFAULT 0,
            {q("FailedModules")} INT NOT NULL DEFAULT 0,
            {q("Source")} {Text(64)} NOT NULL DEFAULT 'Vision',
            {q("CreatedAt")} {DateTimeType()} NOT NULL");

    }

    /// <summary>老库平滑升级：缺列则补。三种库都不支持 ADD COLUMN IF NOT EXISTS，只能先查后加。</summary>
    private async Task MigrateAsync(IDbConnection conn)
    {
        await EnsureColumnAsync(conn, "users", "MenuOverride", $"ADD COLUMN {D.Quote("MenuOverride")} {Bool()} NOT NULL DEFAULT {False()}");
        await EnsureColumnAsync(conn, "users", "Avatar", $"ADD COLUMN {D.Quote("Avatar")} {Text(256)} NULL");
        await EnsureColumnAsync(conn, "menus", "ResourceKey", $"ADD COLUMN {D.Quote("ResourceKey")} {Text(128)} NULL");

        // 菜单唯一性：按「同级 + 资源键」而不是「同级 + 显示名」。
        //
        // 为什么必须改：平台是多模块共用一张 menus 表的，而不同模块天然会有同名分组 ——
        // WMS 与 MES 都有「基础数据」，WMS 与 AM档案 都有「基础数据」，
        // WMS 与 ERP 都有「库存管理」，WCS 与 MES 都有「设备管理」。
        // 旧约束 (ParentId, Name) 让这些同名根**物理上无法共存**：后插的模块只能复用
        // 先插模块那一行，于是它下面的页面全部跟着「换了国籍」——
        // 表现为某个模块的功能页面出现在另一个模块的左侧菜单里，且原模块该分组直接消失。
        // 菜单的稳定标识本来就是 ResourceKey（EnsureMenuAsync 首先按它查找），
        // 所以唯一约束也应该建在 ResourceKey 上。
        // 同一大模块内的重名仍然由 EnsureMenuAsync 的回退分支合并掉，界面不会出现重名项。
        await MigrateMenuUniqueIndexAsync(conn);
        await MigrateSystemMenuKeysAsync(conn);
        await EnsureUniqueIndexAsync(conn, "roles", "uk_role_code", "RoleCode");
        await EnsureUniqueIndexAsync(conn, "users", "uk_user_name", "UserName");
        await EnsureUniqueIndexAsync(conn, "role_menus", "uk_role_menu", "RoleId", "MenuId");
        await EnsureUniqueIndexAsync(conn, "user_roles", "uk_user_role", "UserId", "RoleId");
        await EnsureUniqueIndexAsync(conn, "user_menus", "uk_user_menu", "UserId", "MenuId");
        await EnsureUniqueIndexAsync(conn, "role_permissions", "uk_role_permission", "RoleId", "PermissionCode");
    }

    /// <summary>
    /// 平台管理页的资源键迁移：<c>Menu.Wcs.*</c> → <c>Menu.System.*</c>。
    /// <para>
    /// 部门 / 岗位 / 字典 / 通知公告 / 操作日志 / 登录日志 6 页维护的是平台自身的
    /// 组织与运行数据（2026-10 两平台一致性比对 P1：这 6 项已实现但被放在 WCS 插件内），
    /// 它们的归属大模块应当是「系统管理」。资源键是菜单的稳定标识，
    /// 种子按它幂等，**不先把老库的键改掉就会插出 6 条重复菜单**
    ///（老行 + 新行，用户看到两个「部门管理」，点哪个都可能没数据）。
    /// </para>
    /// <para>
    /// 只改 ResourceKey、不碰 Id，所以 <c>role_menus</c> 里按 MenuId 授的权不受影响。
    /// </para>
    /// </summary>
    private async Task MigrateSystemMenuKeysAsync(IDbConnection conn)
    {
        // 老键 → 新键（只列平台管理页；参数设置仍属 WCS，不动）
        (string Old, string New)[] renames =
        {
            ("Menu.Wcs.Department", "Menu.System.Department"),
            ("Menu.Wcs.Post", "Menu.System.Post"),
            ("Menu.Wcs.Dict", "Menu.System.Dict"),
            ("Menu.Wcs.Notice", "Menu.System.Notice"),
            ("Menu.Wcs.OperLog", "Menu.System.OperLog"),
            ("Menu.Wcs.LoginLog", "Menu.System.LoginLog"),
        };

        try
        {
            // 菜单表可能还没建（全新库时本方法先于建表执行），此时无事可做
            var exists = await conn.ExecuteScalarAsync<object>(D.TableExistsSql("menus"));
            if (exists is null || Convert.ToInt64(exists) == 0) return;

            foreach (var (oldKey, newKey) in renames)
            {
                var rows = await conn.ExecuteAsync(
                    $"UPDATE {D.Quote("menus")} SET {D.Quote("ResourceKey")} = @NewKey " +
                    $"WHERE {D.Quote("ResourceKey")} = @OldKey",
                    new { NewKey = newKey, OldKey = oldKey });

                if (rows > 0)
                    _logger?.LogInformation("菜单资源键迁移：{Old} → {New}（{Rows} 行）", oldKey, newKey, rows);
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "菜单资源键迁移失败（不影响启动）");
        }
    }

    /// <summary>
    /// 菜单唯一索引迁移：(ParentId, Name) → (ParentId, ResourceKey)。
    /// <para>
    /// 旧库上 <c>uk_menu</c> 是按显示名建的，必须先删掉，否则跨模块同名分组插不进去
    /// （种子会直接撞 <c>Duplicate entry</c>）。新索引换名建，避免与旧索引混淆；
    /// 建索引前的重复行清理沿用 <see cref="EnsureUniqueIndexAsync"/> 的老办法。
    /// </para>
    /// </summary>
    private async Task MigrateMenuUniqueIndexAsync(IDbConnection conn)
    {
        try
        {
            var legacy = Convert.ToInt64(
                await conn.ExecuteScalarAsync<object>(D.IndexExistsSql("menus", "uk_menu")) ?? 0);
            if (legacy > 0)
            {
                await conn.ExecuteAsync(D.DropIndexSql("menus", "uk_menu"));
                _logger?.LogInformation("菜单唯一索引迁移：已删除按显示名的旧索引 uk_menu");
            }
        }
        catch (Exception ex)
        {
            // 删不掉旧索引后面建新索引也可能失败，但不该把程序挡在启动阶段
            _logger?.LogWarning(ex, "删除旧菜单唯一索引失败（不影响启动）");
        }

        await EnsureUniqueIndexAsync(conn, "menus", "uk_menu_key", "ParentId", "ResourceKey");
    }

    /// <summary>
    /// 确保唯一索引存在：先清掉历史重复行（保留 Id 最小的一条），再建索引。
    /// 建索引失败只告警不中断启动——老库若仍有约束冲突，不应把程序挡在门外。
    /// </summary>
    private async Task EnsureUniqueIndexAsync(IDbConnection conn, string table, string index, params string[] columns)
    {
        try
        {
            if (Convert.ToInt64(await conn.ExecuteScalarAsync<object>(D.IndexExistsSql(table, index)) ?? 0) > 0)
                return;

            await DeleteDuplicateRowsAsync(conn, table, columns);

            var quoted = string.Join(", ", columns.Select(D.Quote));
            await conn.ExecuteAsync(D.CreateUniqueIndexSql(table, index, quoted));
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "创建唯一索引失败：{Table}.{Index}（不影响启动）", table, index);
        }
    }

    /// <summary>按列分组删除重复行，只保留 Id 最小的一条。</summary>
    private async Task DeleteDuplicateRowsAsync(IDbConnection conn, string table, string[] columns)
    {
        var cols = string.Join(", ", columns.Select(D.Quote));
        var id = D.Quote("Id");

        // 子查询再包一层：MySQL 不允许在 DELETE 的 WHERE 里直接引用目标表
        await conn.ExecuteAsync(
            $"DELETE FROM {D.Quote(table)} WHERE {id} NOT IN " +
            $"(SELECT {id} FROM (SELECT MIN({id}) AS {id} FROM {D.Quote(table)} GROUP BY {cols}) AS keep_rows)");
    }

    // ---------------------------------------------------------------- 种子

    private async Task SeedAsync(IDbConnection conn)
    {
        // 平台化收敛：历史版本曾把 WCS/WMS/MES/IoT 及九大管理模块（BPM/OA/HRM/…）的
        // 菜单种子写进本表。这些业务插件已从解决方案移除，但存量数据库里残留的菜单行
        // 仍会被菜单服务读出并显示（菜单以数据库为准，不依赖插件 DLL 是否存在）。
        // 因此每次初始化先按 ResourceKey 前缀清掉这些子系统菜单及其授权，保证新旧库一致。
        await PurgeRemovedSubsystemMenusAsync(conn);

        var adminRoleId = await EnsureRoleAsync(conn, "admin", "管理员", "拥有全部权限");
        var userRoleId = await EnsureRoleAsync(conn, "user", "普通用户", "基础权限");

        var adminUserId = await EnsureUserAsync(conn, "admin", "系统管理员", "admin123");

        // —— 菜单树（ResourceKey 让菜单名随语言一键切换）——
        var homeId = await EnsureMenuAsync(conn, 0, "首页", "Home", "Menu.Home",
            "WhTechGP.Presentation.Views.HomeView", "Home", 1, false);

        var systemId = await EnsureMenuAsync(conn, 0, "系统管理", "System Management", "Menu.System",
            null, "Cog", 10, false);

        // 用户管理原由 GP.Plugins.UserManagement 插件提供，插件已从平台移除，
        // 不再写入该菜单（否则是点击无内容的死链）。存量菜单由清理方法统一移除。

        var roleMgrId = await EnsureMenuAsync(conn, systemId, "角色权限", "Roles & Permissions", "Menu.RoleManagement",
            "WhTechGP.Presentation.Views.RoleManagementView", "ShieldAccount", 2, false);

        var logViewId = await EnsureMenuAsync(conn, systemId, "日志管理", "Logs", "Menu.Logs",
            "WhTechGP.Presentation.Views.LogViewerView", "FileDocument", 3, false);

        var backupId = await EnsureMenuAsync(conn, systemId, "数据库备份", "Database Backup", "Menu.Backup",
            "WhTechGP.Presentation.Views.BackupView", "Database", 4, false);

        var pluginId = await EnsureMenuAsync(conn, systemId, "插件管理", "Plugins", "Menu.Plugins",
            "WhTechGP.Presentation.Views.PluginManagerView", "Puzzle", 5, false);

        var monitorId = await EnsureMenuAsync(conn, systemId, "系统监控", "System Monitor", "Menu.Monitor",
            "WhTechGP.Presentation.Views.SystemMonitorView", "MonitorDashboard", 6, false);

        // 报表中心/报表列表原由 GP.Plugins.ReportCenter 插件提供，插件已移除，不再写入。

        var aboutId = await EnsureMenuAsync(conn, 0, "关于", "About", "Menu.About",
            "WhTechGP.Presentation.Views.AboutView", "Information", 90, false);

        // —— 插件/业务模块菜单：全部来自 appsettings.json 的 Catalog:MenuSeeds ——
        // WpfTypeName 约定：pane: 前缀 = 激活插件注册的停靠面板；action: 前缀 = 执行插件登记的动作。
        // 核心层不出现任何业务模块名；新增模块只加配置行，权限按 Roles 授予。
        var seededMenus = new List<(PlatformCatalog.MenuSeed Seed, long Id)>();
        foreach (var seed in PlatformCatalog.MenuSeeds)
        {
            if (string.IsNullOrWhiteSpace(seed.ResourceKey) || string.IsNullOrWhiteSpace(seed.WpfTypeName))
            {
                _logger?.LogWarning("跳过不完整菜单种子：{ResourceKey}", seed.ResourceKey);
                continue;
            }

            var id = await EnsureMenuAsync(conn, seed.ParentId, seed.Name, seed.NameEn,
                seed.ResourceKey, seed.WpfTypeName, seed.Icon, seed.Sort, true);
            seededMenus.Add((seed, id));
        }

        await EnsureUserRoleAsync(conn, adminUserId, adminRoleId);

        await EnsurePermissionAsync(conn, adminRoleId, "*", "超级权限");
        await EnsurePermissionAsync(conn, userRoleId, "system.viewDashboard", "查看系统监控");
        await EnsurePermissionAsync(conn, userRoleId, "report.view", "查看报表");

        var allMenuIds = new[]
        {
            homeId, systemId, roleMgrId, logViewId,
            backupId, pluginId, monitorId, aboutId,
        };

        foreach (var menuId in allMenuIds.Concat(seededMenus.Select(s => s.Id)))
            await EnsureRoleMenuAsync(conn, adminRoleId, menuId);

        foreach (var menuId in new[] { homeId, aboutId }
                     .Concat(seededMenus.Where(s => PlatformCatalog.IsSeedGrantedTo(s.Seed, "user"))
                                        .Select(s => s.Id)))
            await EnsureRoleMenuAsync(conn, userRoleId, menuId);

        // 菜单种子全部跑完后，归还「被同名分组认领走」的页面。
        // 必须在最后做：此时每个模块自己的同名根都已经存在，才有地方可还。
        await RepairMisplacedMenusAsync(conn);

        // 最后体检：确认没有「父分组不存在」的孤儿菜单。
        // 光靠 EnsureMenuAsync 同步 ParentId 只能治本行，一旦将来又有新的父级重建路径，
        // 孤儿行会静默地让整片功能页从菜单树里消失（点不到、也无报错），所以这里必须留痕。
        await ReportOrphanMenusAsync(conn);
    }

    /// <summary>
    /// 清理已下线业务子系统的存量菜单。名单来自 appsettings.json 的
    /// <c>Catalog:RemovedMenuPrefixes</c> / <c>Catalog:RemovedMenuKeys</c>，核心代码不认识任何
    /// 具体业务模块。菜单以数据库为准、不依赖插件 DLL，删除菜单时同步清掉
    /// role_menus / user_menus 授权，避免留下指向不存在菜单的孤儿授权。
    /// </summary>
    private static readonly string[] FallbackRemovedPrefixes = Array.Empty<string>();

    /// <summary>未配置目录时仍要清掉的平台自带死链（视图实现已随插件移除）。</summary>
    private static readonly string[] FallbackRemovedKeys =
    {
        "Menu.UserManagement", "Menu.ReportList", "Menu.Reports",
    };

    private static IReadOnlyList<string> RemovedMenuPrefixes
        => PlatformCatalog.RemovedPrefixes.Count > 0
            ? PlatformCatalog.RemovedPrefixes
            : FallbackRemovedPrefixes;

    private static IReadOnlyList<string> RemovedExactMenuKeys
        => PlatformCatalog.RemovedExactKeys.Count > 0
            ? PlatformCatalog.RemovedExactKeys
            : FallbackRemovedKeys;

    private async Task PurgeRemovedSubsystemMenusAsync(IDbConnection conn)
    {
        try
        {
            // 表可能尚未创建（首次初始化走 CreateTablesAsync 之后的顺序：本方法在 SeedAsync 内，表已存在）
            var q = D.Quote;
            var key = q("ResourceKey");
            var id = q("Id");
            var menus = q("menus");
            var roleMenus = q("role_menus");
            var userMenus = q("user_menus");
            var menuId = q("MenuId");
            var pPrefix = D.ParameterPrefix + "prefix";
            var pKey = D.ParameterPrefix + "key";

            // 删除一批菜单前，先清掉指向它们的角色/用户授权，避免孤儿授权
            async Task DeleteByWhereAsync(string whereClause, object param, string label)
            {
                var ids = (await conn.QueryAsync<long>(
                    $"SELECT {id} FROM {menus} WHERE {whereClause}", param)).ToList();

                if (ids.Count == 0) return;

                foreach (var menuIdValue in ids)
                {
                    await conn.ExecuteAsync($"DELETE FROM {roleMenus} WHERE {menuId} = @mid", new { mid = menuIdValue });
                    await conn.ExecuteAsync($"DELETE FROM {userMenus} WHERE {menuId} = @mid", new { mid = menuIdValue });
                }

                var deleted = await conn.ExecuteAsync($"DELETE FROM {menus} WHERE {whereClause}", param);
                if (deleted > 0)
                    _logger?.LogInformation("平台化清理：已移除菜单 {Label} 共 {Count} 项", label, deleted);
            }

            // 1) 子系统菜单：既要删一级分组本身（ResourceKey 恰等于前缀，如 "Menu.Wcs"），
            //    也要删其子项（"Menu.Wcs.xxx"）。两步都参数化，避免跨库拼接差异。
            foreach (var rawPrefix in RemovedMenuPrefixes)
            {
                await DeleteByWhereAsync($"{key} = {pKey}", new { key = rawPrefix }, rawPrefix + "(根)");
                await DeleteByWhereAsync($"{key} LIKE {pPrefix}", new { prefix = rawPrefix + ".%" }, rawPrefix);
            }

            // 2) 插件移除后成为死链的平台层菜单：按 ResourceKey 精确匹配
            foreach (var exactKey in RemovedExactMenuKeys)
                await DeleteByWhereAsync($"{key} = {pKey}", new { key = exactKey }, exactKey);
        }
        catch (Exception ex)
        {
            // 清理失败不应阻断启动；记录后可手动处理
            _logger?.LogWarning(ex, "清理已移除子系统菜单失败（不影响启动）");
        }
    }

    /// <summary>
    /// 孤儿菜单体检：<c>ParentId</c> 指向的行不存在时，该行（及其子树）不会出现在任何菜单树里，
    /// 用户表现为「功能页整片消失」。这里只做诊断与告警，不做自动挂载——
    /// 正确的父级只有种子知道，猜错会把页面挂到别的模块下，比不挂更难查。
    /// </summary>
    private async Task ReportOrphanMenusAsync(IDbConnection conn)
    {
        try
        {
            var orphanSql =
                "SELECT m." + D.Quote("Id") + " AS " + D.Quote("Id") + ", " +
                "m." + D.Quote("ParentId") + " AS " + D.Quote("ParentId") + ", " +
                "m." + D.Quote("Name") + " AS " + D.Quote("Name") + ", " +
                "m." + D.Quote("ResourceKey") + " AS " + D.Quote("ResourceKey") + " " +
                "FROM " + D.Quote("menus") + " m " +
                "WHERE m." + D.Quote("ParentId") + " <> 0 AND NOT EXISTS (" +
                "SELECT 1 FROM " + D.Quote("menus") + " p WHERE p." + D.Quote("Id") +
                " = m." + D.Quote("ParentId") + ")";

            var orphans = (await conn.QueryAsync<OrphanMenuRow>(orphanSql)).ToList();

            if (orphans.Count == 0) return;

            _logger?.LogWarning(
                "菜单体检：发现 {Count} 条孤儿菜单（父行不存在，页面不会出现在菜单树里）：{Detail}",
                orphans.Count,
                string.Join("；", orphans.Take(10).Select(o => $"Id={o.Id}/{o.Name}[{o.ResourceKey}]→父{o.ParentId}")));
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "菜单孤儿体检失败（不影响启动）");
        }
    }

    /// <summary>孤儿菜单体检的行投影（列名与 SQL 别名一一对应）。</summary>
    private sealed class OrphanMenuRow
    {
        public long Id { get; set; }
        public long ParentId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? ResourceKey { get; set; }
    }

    /// <summary>
    /// 归还错挂的菜单：把「挂在别的模块同名分组下」的页面搬回本模块的同名根。
    /// <para>
    /// 场景：WMS 与 AM档案 都有「基础数据」分组。历史版本的
    /// <see cref="EnsureMenuAsync"/> 回退按 (Name, ParentId) 匹配，后插的模块会把
    /// 先插模块的分组<b>整行认领</b>，于是挂在它下面的页面（即便是
    /// <c>Menu.Wms.Item</c> 这种明确带模块前缀的）也跟着跑到了 AM档案 的左侧菜单里。
    /// 新版回退已限定同一大模块，但库里那批已经被认领走的历史数据不会自己回来，
    /// 所以这里按「同名根 + 本模块」重新挂载一次。
    /// </para>
    /// <para>
    /// 判据保守：只有当「子节点的模块 ≠ 父节点的模块」且「子节点所属模块下确实存在
    /// 一个同名的根节点」时才搬。这样只会搬回确实是错挂的行，
    /// 宿主自身的 <c>Menu.Backup</c> / <c>Menu.Logs</c>（前缀未登记，归属回落到 WCS）
    /// 这类行因为找不到同名根而原样不动，不会被误搬。
    /// </para>
    /// </summary>
    private async Task RepairMisplacedMenusAsync(IDbConnection conn)
    {
        var rows = (await conn.QueryAsync<(long Id, long ParentId, string Name, string? ResourceKey)>(
            $"SELECT {D.Quote("Id")} AS {D.Quote("Id")}, {D.Quote("ParentId")} AS {D.Quote("ParentId")}, " +
            $"{D.Quote("Name")} AS {D.Quote("Name")}, {D.Quote("ResourceKey")} AS {D.Quote("ResourceKey")} " +
            $"FROM {D.Quote("menus")}")).ToList();

        var byId = rows.ToDictionary(r => r.Id, r => r);

        // (根节点名字, 大模块) → 该模块下同名根的 Id
        // 只登记「资源键带明确模块前缀」的根：没有前缀的根（如宿主「报表中心」）
        // 不属于任何模块，不可能成为归还目标
        var rootByNameModule = new Dictionary<(string, string), long>();
        foreach (var r in rows)
        {
            if (r.ParentId != 0) continue;
            if (!MenuModuleProjection.TryGetModuleByPrefix(r.ResourceKey, out var module)) continue;
            var k = (r.Name, module);
            if (!rootByNameModule.ContainsKey(k)) rootByNameModule[k] = r.Id;
        }

        var moved = 0;
        foreach (var r in rows)
        {
            if (r.ParentId == 0) continue;
            if (!byId.TryGetValue(r.ParentId, out var parent)) continue;

            // 两端都必须是「带明确模块前缀」的键：宿主 Menu.Logs 这类无前缀的键
            // 只是被兜底规则划给了 WCS，不是真的挂错了父级
            if (!MenuModuleProjection.TryGetModuleByPrefix(parent.ResourceKey, out var parentModule)) continue;
            if (!MenuModuleProjection.TryGetModuleByPrefix(r.ResourceKey, out var ownModule)) continue;
            if (parentModule == ownModule) continue;

            if (!rootByNameModule.TryGetValue((parent.Name, ownModule), out var target)) continue;
            if (target == r.ParentId) continue;

            await conn.ExecuteAsync(
                $"UPDATE {D.Quote("menus")} SET {D.Quote("ParentId")} = @Target WHERE {D.Quote("Id")} = @Id",
                new { Target = target, Id = r.Id });
            moved++;
        }

        if (moved > 0)
            _logger?.LogInformation("菜单错挂归还：{Count} 个页面已搬回本模块的同名分组", moved);
    }















    // ---------------------------------------------------------------- Ensure 系列

    private async Task CreateTableAsync(IDbConnection conn, string table, string columns)
    {
        var exists = await conn.ExecuteScalarAsync<object>(D.TableExistsSql(table));
        if (exists is not null && Convert.ToInt64(exists) > 0) return;

        try
        {
            await conn.ExecuteAsync($"CREATE TABLE {D.Quote(table)} ({columns})");
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "建表失败：{Table}", table);
        }
    }

    private async Task EnsureColumnAsync(IDbConnection conn, string table, string column, string addClause)
    {
        try
        {
            var exists = await conn.ExecuteScalarAsync<object>(D.ColumnExistsSql(table, column));
            if (exists is not null && Convert.ToInt64(exists) > 0) return;

            // SQL Server 的 ALTER TABLE 不支持 ADD COLUMN 关键字
            var clause = D.Provider == DatabaseProvider.SqlServer
                ? addClause.Replace("ADD COLUMN ", "ADD ")
                : addClause;

            await conn.ExecuteAsync($"ALTER TABLE {D.Quote(table)} {clause}");
        }
        catch (Exception ex)
        {
            _logger?.LogDebug(ex, "加列跳过：{Table}.{Column}", table, column);
        }
    }

    private async Task<long> EnsureRoleAsync(IDbConnection conn, string code, string name, string desc)
    {
        var existing = await conn.ExecuteScalarAsync<object>(
            $"SELECT {Top1}{D.Quote("Id")} FROM {D.Quote("roles")} WHERE {D.Quote("RoleCode")} = @Code {Limit1}",
            new { Code = code });

        if (existing is not null) return Convert.ToInt64(existing);

        var sql = $"INSERT INTO {D.Quote("roles")} ({D.Quote("RoleCode")}, {D.Quote("RoleName")}, {D.Quote("Description")}) " +
                  $"VALUES (@Code, @Name, @Desc); {D.IdentitySelect}";

        var raw = await conn.ExecuteScalarAsync<object>(sql, new { Code = code, Name = name, Desc = desc });
        return raw is null ? 0 : Convert.ToInt64(raw);
    }

    private async Task<long> EnsureUserAsync(IDbConnection conn, string userName, string displayName, string password)
    {
        var existing = await conn.ExecuteScalarAsync<object>(
            $"SELECT {Top1}{D.Quote("Id")} FROM {D.Quote("users")} WHERE {D.Quote("UserName")} = @UserName {Limit1}",
            new { UserName = userName });

        if (existing is not null) return Convert.ToInt64(existing);

        var sql = $"INSERT INTO {D.Quote("users")} ({D.Quote("UserName")}, {D.Quote("DisplayName")}, {D.Quote("PasswordHash")}, " +
                  $"{D.Quote("Email")}, {D.Quote("IsEnabled")}, {D.Quote("CreatedAt")}) " +
                  $"VALUES (@UserName, @DisplayName, @Hash, @Email, {True()}, {D.NowSql}); {D.IdentitySelect}";

        var raw = await conn.ExecuteScalarAsync<object>(sql, new
        {
            UserName = userName,
            DisplayName = displayName,
            Hash = AuthService.HashPassword(password),
            Email = userName + "@example.com",
        });

        return raw is null ? 0 : Convert.ToInt64(raw);
    }

    private async Task<long> EnsureMenuAsync(
        IDbConnection conn, long parentId, string name, string nameEn, string resourceKey,
        string? wpfTypeName, string? icon, int sort, bool isPlugin)
    {
        object? existing = null;

        // 优先按 ResourceKey 匹配：ResourceKey 是每个菜单的稳定唯一标识。
        // 为什么不能只用 (Name, ParentId)：WMS 与 MES 都有「基础数据」「仓库管理」这类同名分组，
        // 若按 (Name, ParentId) 幂等，后插的模块会把先插模块的同名分组复用掉，
        // 导致子菜单挂错父级（菜单树错乱）。
        if (!string.IsNullOrWhiteSpace(resourceKey))
        {
            existing = await conn.ExecuteScalarAsync<object>(
                $"SELECT {Top1}{D.Quote("Id")} FROM {D.Quote("menus")} " +
                $"WHERE {D.Quote("ResourceKey")} = @ResourceKey {Limit1}",
                new { ResourceKey = resourceKey });
        }

        // 回退：无 ResourceKey 的旧数据仍按 (Name, ParentId) 匹配，保证向后兼容。
        // 但**必须限定同一大模块**：WMS 与 AM档案都有「基础数据」、WMS 与 MES 都有
        // 「库存管理」、WCS 与 MES 都有「设备管理」。若不限定，后插的模块会把先插
        // 模块的同名分组行整行认领走（ResourceKey / WpfTypeName 被覆盖），
        // 挂在它下面的页面会跟着「换了国籍」——表现为某个模块的功能页面
        // 出现在另一个模块的左侧菜单里，且原模块该分组直接消失。
        // 同模块同名（宿主与 WCS 的两条「系统管理」、两条「首页」）仍然合并，
        // 这是一直以来的既定行为，保留。
        if (existing is null && !string.IsNullOrWhiteSpace(name))
        {
            var candidates = (await conn.QueryAsync<(long Id, string? ResourceKey)>(
                $"SELECT {D.Quote("Id")} AS {D.Quote("Id")}, {D.Quote("ResourceKey")} AS {D.Quote("ResourceKey")} " +
                $"FROM {D.Quote("menus")} WHERE {D.Quote("Name")} = @Name AND {D.Quote("ParentId")} = @ParentId",
                new { Name = name, ParentId = parentId })).ToList();

            var ourModule = MenuModuleProjection.GetModuleResourceKeyByKey(resourceKey);

            // 遗留行（没有 ResourceKey 的历史菜单）优先认领：它们是同一个菜单的旧数据，
            // 不认领就会在同级多出一条重名菜单
            var legacy = candidates.FirstOrDefault(c => string.IsNullOrWhiteSpace(c.ResourceKey));
            if (legacy.Id != 0)
            {
                existing = legacy.Id;
            }
            else
            {
                var same = candidates.FirstOrDefault(
                    c => MenuModuleProjection.GetModuleResourceKeyByKey(c.ResourceKey) == ourModule);
                if (same.Id != 0) existing = same.Id;
            }
        }

        if (existing is not null)
        {
            var id = Convert.ToInt64(existing);

            // 已存在则同步最新定义：升级时新增的页面类型/本地化键/排序能自动生效。
            //
            // ParentId **必须一起同步**，否则会产生「父分组不在、子页面永远点不到」的孤儿菜单：
            // 同名分组（WMS 与 MES 都有「基础数据」、WMS 与 ERP 都有「库存管理」）在按
            // (ParentId, Name) 幂等的历史版本里无法共存，唯一索引迁到 ResourceKey 之后，
            // 种子会给后来者**新建**一行父分组（Id 变了），而按 ResourceKey 命中的旧子行
            // 只更新了显示字段、ParentId 仍指向早已不存在的老父行。
            // 表现为：menus 行数与页面定义都在，菜单树里却少一整片功能页
            //（实测踩到 31 条：MES 15、ERP 7、WMS 5、Archive 4）。
            // 资源键在种子内全局唯一（已核验 0 重复），改挂父级不会撞 uk_menu_key。
            await conn.ExecuteAsync(
                $"UPDATE {D.Quote("menus")} SET {D.Quote("ParentId")} = @ParentId, {D.Quote("WpfTypeName")} = @WpfTypeName, " +
                $"{D.Quote("ResourceKey")} = @ResourceKey, {D.Quote("Icon")} = @Icon, {D.Quote("Sort")} = @Sort, " +
                $"{D.Quote("NameEn")} = @NameEn WHERE {D.Quote("Id")} = @Id",
                new { ParentId = parentId, WpfTypeName = wpfTypeName, ResourceKey = resourceKey, Icon = icon, Sort = sort, NameEn = nameEn, Id = id });

            return id;
        }

        var insert = $"INSERT INTO {D.Quote("menus")} ({D.Quote("ParentId")}, {D.Quote("Name")}, {D.Quote("NameEn")}, " +
                     $"{D.Quote("ResourceKey")}, {D.Quote("WpfTypeName")}, {D.Quote("Icon")}, {D.Quote("Sort")}, " +
                     $"{D.Quote("IsVisible")}, {D.Quote("IsPlugin")}) " +
                     $"VALUES (@ParentId, @Name, @NameEn, @ResourceKey, @WpfTypeName, @Icon, @Sort, {True()}, @IsPlugin); {D.IdentitySelect}";

        var raw = await conn.ExecuteScalarAsync<object>(insert, new
        {
            ParentId = parentId,
            Name = name,
            NameEn = nameEn,
            ResourceKey = resourceKey,
            WpfTypeName = wpfTypeName,
            Icon = icon,
            Sort = sort,
            IsPlugin = isPlugin ? 1 : 0,
        });

        return raw is null ? 0 : Convert.ToInt64(raw);
    }

    private async Task EnsureUserRoleAsync(IDbConnection conn, long userId, long roleId)
    {
        var exists = await conn.ExecuteScalarAsync<object>(
            $"SELECT {Top1}{D.Quote("Id")} FROM {D.Quote("user_roles")} " +
            $"WHERE {D.Quote("UserId")} = @UserId AND {D.Quote("RoleId")} = @RoleId {Limit1}",
            new { UserId = userId, RoleId = roleId });

        if (exists is not null) return;

        await conn.ExecuteAsync(
            $"INSERT INTO {D.Quote("user_roles")} ({D.Quote("UserId")}, {D.Quote("RoleId")}) VALUES (@UserId, @RoleId)",
            new { UserId = userId, RoleId = roleId });
    }

    private async Task EnsureRoleMenuAsync(IDbConnection conn, long roleId, long menuId)
    {
        var exists = await conn.ExecuteScalarAsync<object>(
            $"SELECT {Top1}{D.Quote("Id")} FROM {D.Quote("role_menus")} " +
            $"WHERE {D.Quote("RoleId")} = @RoleId AND {D.Quote("MenuId")} = @MenuId {Limit1}",
            new { RoleId = roleId, MenuId = menuId });

        if (exists is not null) return;

        await conn.ExecuteAsync(
            $"INSERT INTO {D.Quote("role_menus")} ({D.Quote("RoleId")}, {D.Quote("MenuId")}) VALUES (@RoleId, @MenuId)",
            new { RoleId = roleId, MenuId = menuId });
    }

    private async Task EnsurePermissionAsync(IDbConnection conn, long roleId, string permissionCode, string? description)
    {
        try
        {
            var exists = await conn.ExecuteScalarAsync<object>(
                $"SELECT {Top1}{D.Quote("Id")} FROM {D.Quote("role_permissions")} " +
                $"WHERE {D.Quote("RoleId")} = @RoleId AND {D.Quote("PermissionCode")} = @Code {Limit1}",
                new { RoleId = roleId, Code = permissionCode });

            if (exists is not null) return;

            await conn.ExecuteAsync(
                $"INSERT INTO {D.Quote("role_permissions")} ({D.Quote("RoleId")}, {D.Quote("PermissionCode")}, {D.Quote("Description")}) " +
                $"VALUES (@RoleId, @Code, @Description)",
                new { RoleId = roleId, Code = permissionCode, Description = description });
        }
        catch (Exception ex)
        {
            // role_permissions 表已在本类 CreateTablesAsync 中自建；此处容错仅为兼容极端启动顺序
            _logger?.LogDebug(ex, "写入角色权限跳过：{Code}", permissionCode);
        }
    }

    // ---------------------------------------------------------------- 类型映射

    private string Text(int length) => D.Provider == DatabaseProvider.MySql
        ? $"VARCHAR({length})"
        : $"NVARCHAR({length})";

    private string LongText() => D.Provider switch
    {
        DatabaseProvider.MySql => "TEXT",
        DatabaseProvider.SqlServer => "NVARCHAR(MAX)",
        _ => "TEXT",
    };

    private string BigInt() => "BIGINT";

    private string Bool() => D.Provider == DatabaseProvider.SqlServer ? "BIT" : "TINYINT(1)";

    private string True() => "1";

    private string False() => "0";

    private string DateTimeType() => D.Provider switch
    {
        DatabaseProvider.MySql => "DATETIME",
        DatabaseProvider.SqlServer => "DATETIME2",
        _ => "TEXT",
    };

}
