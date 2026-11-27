using System.Collections.Concurrent;

namespace WhTechGP.Application.Plugins;

/// <summary>
/// 插件菜单动作注册表。
/// <para>
/// 有些插件菜单项不是「打开一个页面」，而是「执行一个动作」——例如机器视觉插件的
/// 「新建方案 / 运行一次 / 停止」，执行体是插件内部的命令（弹窗、启动流程等），
/// 并没有可停靠的 WPF 页面。插件在 <c>InitializeAsync</c> 里把
/// <c>action:Vision.RunOnce</c> 这样的键登记进来，主窗口点击菜单时优先查本表，
/// 命中则执行动作、不进入页面导航。
/// </para>
/// <para>
/// 键约定：<c>action:&lt;插件域&gt;.&lt;动作名&gt;</c>，与菜单的 WpfTypeName 一致；
/// 权限体系按 WpfTypeName 过滤菜单，动作型菜单因此天然纳入 role_menus 授权。
/// </para>
/// </summary>
public interface IMenuActionRegistry
{
    /// <summary>登记一个菜单动作执行体（同键重复登记以后者为准）。</summary>
    void Register(string actionKey, Action execute);

    /// <summary>登记动作并记录来源插件（供插件禁用时清理）。</summary>
    void Register(string pluginId, string actionKey, Action execute);

    /// <summary>移除某插件登记的全部动作（插件禁用/卸载时调用）。</summary>
    void UnregisterAll(string pluginId);

    /// <summary>是否是动作型导航键（action: 前缀）。</summary>
    bool IsActionKey(string? wpfTypeName);

    /// <summary>尝试执行动作。返回 false 表示未登记该动作。</summary>
    bool TryExecute(string actionKey);

    /// <summary>
    /// 该动作键是否已登记执行体。<para>
    /// 供自动化验证使用：动作型菜单项点了不会新开页面，无法用「页面打开」判据检查，
    /// 但「漏登记」正是用户看到的「点了没反应」。用它可以只查不执行，避免验证流程
    /// 触发模态弹窗或真实设备动作。</para>
    /// </summary>
    bool IsRegistered(string? actionKey);
}

public sealed class MenuActionRegistry : IMenuActionRegistry
{
    private readonly ConcurrentDictionary<string, (string PluginId, Action Execute)> _actions =
        new(StringComparer.OrdinalIgnoreCase);

    public const string Prefix = "action:";

    public void Register(string actionKey, Action execute)
        => _actions[actionKey] = (string.Empty, execute);

    /// <summary>登记动作并记录来源插件（供插件禁用时清理）。</summary>
    public void Register(string pluginId, string actionKey, Action execute)
        => _actions[actionKey] = (pluginId, execute);

    public void UnregisterAll(string pluginId)
    {
        foreach (var kv in _actions.Where(kv => kv.Value.PluginId == pluginId).ToList())
            _actions.TryRemove(kv.Key, out _);
    }

    public bool IsActionKey(string? wpfTypeName)
        => !string.IsNullOrWhiteSpace(wpfTypeName)
           && wpfTypeName!.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    public bool TryExecute(string actionKey)
    {
        if (!_actions.TryGetValue(actionKey, out var entry)) return false;
        entry.Execute();
        return true;
    }

    public bool IsRegistered(string? actionKey)
        => !string.IsNullOrWhiteSpace(actionKey) && _actions.ContainsKey(actionKey!);
}
