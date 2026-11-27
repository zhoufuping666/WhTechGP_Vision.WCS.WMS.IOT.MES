using WhTechGP.Application.Models;
using WhTechGP.Application.Plugins;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Application.Services;

/// <summary>
/// 菜单服务：根据当前用户权限，从数据库 + 插件贡献中构建菜单树，并负责多语言刷新。
/// <para>
/// 权限口径（与仓储 SQL 保持一致）：
/// <list type="bullet">
/// <item><b>并集模式</b>（默认）：角色菜单 ∪ 用户直授菜单；</item>
/// <item><b>覆盖模式</b>（MenuOverride=1）：只看用户直授菜单。</item>
/// </list>
/// 插件菜单若在数据库中已存在同名记录，则权限完全交给数据库控制；
/// 否则视为「新插件菜单」默认放行，避免出现「装了插件却看不到入口」的困惑。
/// </para>
/// </summary>
public interface IMenuService
{
    /// <summary>为指定用户构建有权限的菜单树。</summary>
    Task<List<NavigationItem>> BuildMenuTreeAsync(long userId);

    /// <summary>判断某用户是否有某 WpfTypeName 的访问权限。</summary>
    Task<bool> HasAccessAsync(long userId, string wpfTypeName);

    /// <summary>
    /// 按当前语言刷新菜单显示名。语言切换后调用，
    /// 也可由调用方订阅 <see cref="ILanguageService.LanguageChanged"/> 触发。
    /// </summary>
    void Localize(IEnumerable<NavigationItem> items);

    /// <summary>菜单树是否已构建（供命令面板等使用）。</summary>
    IReadOnlyList<NavigationItem> CurrentTree { get; }
}

public class MenuService : IMenuService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IEnumerable<IMenuContributor> _contributors;
    private readonly IPluginManager _pluginManager;
    private readonly ILanguageService _languageService;

    private List<NavigationItem> _currentTree = new();

    public MenuService(
        IServiceScopeFactory scopeFactory,
        IEnumerable<IMenuContributor> contributors,
        IPluginManager pluginManager,
        ILanguageService languageService)
    {
        _scopeFactory = scopeFactory;
        _contributors = contributors;
        _pluginManager = pluginManager;
        _languageService = languageService;
    }

    public IReadOnlyList<NavigationItem> CurrentTree => _currentTree;

    public async Task<List<NavigationItem>> BuildMenuTreeAsync(long userId)
    {
        using var scope = _scopeFactory.CreateScope();
        var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var menuRepository = scope.ServiceProvider.GetRequiredService<IMenuRepository>();

        var dbMenus = (await userRepository.GetMenusByUserIdAsync(userId)).ToList();

        // 全部数据库菜单（不受权限过滤），用于判断插件菜单是否已在数据库中
        var allDbMenus = (await menuRepository.GetAllMenusAsync()).ToList();

        var pluginMenus = new List<Menu>();
        foreach (var c in _contributors)
        {
            if (c is IPlugin plugin && !_pluginManager.IsEnabled(plugin.Id)) continue;

            foreach (var m in c.GetMenus())
            {
                if (!string.IsNullOrWhiteSpace(m.PluginId) && !_pluginManager.IsEnabled(m.PluginId)) continue;

                var dbMatch = allDbMenus.FirstOrDefault(x =>
                    string.Equals(x.WpfTypeName, m.WpfTypeName, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(x.Name, m.Key, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(x.NameEn, m.Key, StringComparison.OrdinalIgnoreCase));

                // 已在数据库中 → 权限由 dbMenus 控制，跳过
                if (dbMatch is not null) continue;

                pluginMenus.Add(new Menu
                {
                    Id = 0,
                    ParentId = m.ParentId,
                    Name = m.Name,
                    NameEn = m.NameEn,
                    ResourceKey = m.ResourceKey,
                    WpfTypeName = m.WpfTypeName,
                    Icon = m.Icon,
                    Sort = m.Sort,
                    IsVisible = true,
                    IsPlugin = true,
                });
            }
        }

        var tree = BuildTree(dbMenus.Concat(pluginMenus));
        Localize(tree);

        _currentTree = tree;
        return tree;
    }

    public async Task<bool> HasAccessAsync(long userId, string wpfTypeName)
    {
        using var scope = _scopeFactory.CreateScope();
        var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var menus = await userRepository.GetMenusByUserIdAsync(userId);
        return menus.Any(m => string.Equals(m.WpfTypeName, wpfTypeName, StringComparison.OrdinalIgnoreCase));
    }

    public void Localize(IEnumerable<NavigationItem> items)
    {
        foreach (var item in items)
        {
            item.DisplayName = ResolveDisplayName(item);

            if (item.Children.Count > 0)
            {
                foreach (var child in item.Children)
                {
                    child.Path = string.IsNullOrEmpty(item.Path) ? item.DisplayName : $"{item.Path} / {item.DisplayName}";
                }

                Localize(item.Children);
            }
        }
    }

    /// <summary>显示名优先级：资源键 → 当前语言选 Name/NameEn → Name。</summary>
    private string ResolveDisplayName(NavigationItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.ResourceKey))
        {
            var localized = _languageService.GetStringOrNull(item.ResourceKey!);
            if (!string.IsNullOrEmpty(localized)) return localized!;
        }

        var isChinese = _languageService.CurrentLanguage.Code.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        var name = isChinese ? item.Name : item.NameEn;

        return string.IsNullOrWhiteSpace(name) ? item.Name : name;
    }

    private static List<NavigationItem> BuildTree(IEnumerable<Menu> menus)
    {
        var items = menus
            .Where(m => m.IsVisible)
            .OrderBy(m => m.Sort)
            .ThenBy(m => m.Id)
            .Select(m => new NavigationItem
            {
                Id = m.Id,
                ParentId = m.ParentId,
                Name = m.Name,
                NameEn = m.NameEn,
                ResourceKey = m.ResourceKey,
                WpfTypeName = m.WpfTypeName,
                Icon = m.Icon,
                Sort = m.Sort,
                IsPlugin = m.IsPlugin,
                IsVisible = m.IsVisible,
            })
            .ToList();

        var lookup = new Dictionary<long, NavigationItem>();
        foreach (var item in items)
        {
            // 插件动态菜单 Id 为 0，不能进字典（会互相覆盖）
            if (item.Id > 0) lookup[item.Id] = item;
        }

        var roots = new List<NavigationItem>();

        foreach (var item in items)
        {
            if (item.ParentId != 0 && lookup.TryGetValue(item.ParentId, out var parent))
                parent.Children.Add(item);
            else
                roots.Add(item);
        }

        return roots;
    }
}
