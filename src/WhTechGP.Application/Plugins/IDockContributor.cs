using WhTechGP.Docking;

namespace WhTechGP.Application.Plugins;

/// <summary>
/// 停靠面板贡献者：插件通过此接口向主窗口工作区贡献文档页或可停靠面板。
/// （对应 WhTech中「插件部件」的概念，但聚焦到 Dock 工作区）
/// </summary>
public interface IDockContributor
{
    /// <summary>返回本插件提供的停靠面板定义。</summary>
    IEnumerable<DockPaneDefinition> GetDockPanes();
}
