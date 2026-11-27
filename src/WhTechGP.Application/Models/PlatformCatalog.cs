using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Configuration;

namespace WhTechGP.Application.Models;

/// <summary>
/// 平台目录：把「哪些业务模块/菜单/历史遗留键存在」从编译期常量变成部署期配置。
/// <para>
/// 核心层（DbInitializer / MenuModuleProjection）只消费本类的通用结构，不再出现
/// WCS / WMS / MES / IoT / 视觉等具体业务清单。新增业务模块 = 改 appsettings.json
/// 的 Catalog 节，无需改平台代码、无需重新编译宿主。
/// </para>
/// <para>
/// 由 App.OnStartup 在创建服务容器前调用 <see cref="Configure"/>；自检 / 快照入口同样
/// 经过 OnStartup，因此所有运行模式共享同一份目录。未配置时退化为「只有系统管理」的
/// 空目录，保证老部署仍能启动。
/// </para>
/// </summary>
public static class PlatformCatalog
{
    public sealed class MenuSeed
    {
        public string Name { get; init; } = string.Empty;
        public string NameEn { get; init; } = string.Empty;
        public string ResourceKey { get; init; } = string.Empty;
        public string WpfTypeName { get; init; } = string.Empty;
        public string Icon { get; init; } = string.Empty;
        public int Sort { get; init; }
        public int ParentId { get; init; }
        /// <summary>可见的角色编码；为空表示 admin + user 全量。</summary>
        public string[] Roles { get; init; } = Array.Empty<string>();
    }

    public sealed class ModuleDefinition
    {
        public string ResourceKey { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string NameEn { get; init; } = string.Empty;
        public string Icon { get; init; } = string.Empty;
        public int Sort { get; init; }
        public string[] Prefixes { get; init; } = Array.Empty<string>();
    }

    private static readonly MenuSeed[] NoSeeds = Array.Empty<MenuSeed>();
    private static readonly ModuleDefinition[] DefaultModules =
    {
        new ModuleDefinition
        {
            ResourceKey = "Menu.System", Name = "系统管理", NameEn = "System",
            Icon = "CogOutline", Sort = 1,
            Prefixes = new[] { "Menu.System", "Menu.Home", "Menu.About", "Menu.RoleManagement",
                               "Menu.Logs", "Menu.Backup", "Menu.Plugins", "Menu.Monitor" },
        },
    };

    private static MenuSeed[] _menuSeeds = NoSeeds;
    private static ModuleDefinition[] _modules = DefaultModules;
    private static string[] _removedPrefixes = Array.Empty<string>();
    private static string[] _removedKeys = Array.Empty<string>();
    private static string[] _systemRootKeys = Array.Empty<string>();
    private static string[] _inlineRootKeys = Array.Empty<string>();

    public static IReadOnlyList<MenuSeed> MenuSeeds => _menuSeeds;
    public static IReadOnlyList<ModuleDefinition> Modules => _modules;
    public static IReadOnlyList<string> RemovedPrefixes => _removedPrefixes;
    public static IReadOnlyList<string> RemovedExactKeys => _removedKeys;
    public static IReadOnlyList<string> SystemRootKeys => _systemRootKeys;
    public static IReadOnlyList<string> InlineRootKeys => _inlineRootKeys;

    public static void Configure(IConfiguration? configuration)
    {
        if (configuration is null) return;

        _menuSeeds = configuration.GetSection("Catalog:MenuSeeds").Get<MenuSeed[]>()
                     ?? NoSeeds;
        var modules = configuration.GetSection("Catalog:Modules").Get<ModuleDefinition[]>();
        _modules = modules is { Length: > 0 } ? modules : DefaultModules;
        _removedPrefixes = configuration.GetSection("Catalog:RemovedMenuPrefixes").Get<string[]>()
                           ?? Array.Empty<string>();
        _removedKeys = configuration.GetSection("Catalog:RemovedMenuKeys").Get<string[]>()
                       ?? Array.Empty<string>();
        _systemRootKeys = configuration.GetSection("Catalog:SystemRootKeys").Get<string[]>()
                          ?? Array.Empty<string>();
        _inlineRootKeys = configuration.GetSection("Catalog:InlineRootKeys").Get<string[]>()
                          ?? Array.Empty<string>();
    }

    /// <summary>按角色编码筛出应授权的种子；角色编码大小写不敏感。</summary>
    public static bool IsSeedGrantedTo(MenuSeed seed, string roleCode)
        => seed.Roles.Length == 0
           || seed.Roles.Any(r => string.Equals(r, roleCode, StringComparison.OrdinalIgnoreCase));

    /// <summary>测试/工具用：恢复默认空目录，避免静态状态跨用例污染。</summary>
    public static void Reset()
    {
        _menuSeeds = NoSeeds;
        _modules = DefaultModules;
        _removedPrefixes = Array.Empty<string>();
        _removedKeys = Array.Empty<string>();
        _systemRootKeys = Array.Empty<string>();
        _inlineRootKeys = Array.Empty<string>();
    }
}
