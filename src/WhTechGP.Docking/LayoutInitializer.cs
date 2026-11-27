using AvalonDock.Layout;

namespace WhTechGP.Docking;

/// <summary>
/// 布局更新策略（沿用 WhTech的 LayoutInitializer 思路）：
/// 新加入的可停靠面板按 <see cref="PaneViewModel.Side"/> 投放到对应的默认停靠区，
/// 避免出现「面板随机浮动」的问题。
/// </summary>
public class LayoutInitializer : ILayoutUpdateStrategy
{
    /// <summary>左侧停靠区名称（与 DockWorkspaceView 中的布局一致）。</summary>
    public const string LeftPaneName = "LeftPane";

    /// <summary>左侧第二停靠区名称（工具箱 + 流程树并排时用）。</summary>
    public const string Left2PaneName = "LeftPane2";

    /// <summary>右侧停靠区名称。</summary>
    public const string RightPaneName = "RightPane";

    /// <summary>底部停靠区名称。</summary>
    public const string BottomPaneName = "BottomPane";

    /// <summary>顶部停靠区名称。</summary>
    public const string TopPaneName = "TopPane";

    public bool BeforeInsertAnchorable(LayoutRoot layout, LayoutAnchorable anchorableToShow, ILayoutContainer destinationContainer)
    {
        // 浮动窗口由 AvalonDock 自行处理
        if (destinationContainer is not null && destinationContainer.FindParent<LayoutFloatingWindow>() is not null)
            return false;

        var side = DockSide.Left;
        if (anchorableToShow.Content is ViewModels.PaneViewModel pane)
            side = pane.Side;

        var paneName = side switch
        {
            DockSide.Right => RightPaneName,
            DockSide.Bottom => BottomPaneName,
            DockSide.Top => TopPaneName,
            DockSide.Left2 => Left2PaneName,
            _ => LeftPaneName,
        };

        var target = layout.Descendents().OfType<LayoutAnchorablePane>()
            .FirstOrDefault(d => d.Name == paneName);

        if (target is not null)
        {
            target.Children.Add(anchorableToShow);
            return true;
        }

        // 兜底：放入第一个可停靠区
        var fallback = layout.Descendents().OfType<LayoutAnchorablePane>().FirstOrDefault();
        if (fallback is not null)
        {
            fallback.Children.Add(anchorableToShow);
            return true;
        }

        return false;
    }

    public void AfterInsertAnchorable(LayoutRoot layout, LayoutAnchorable anchorableShown)
    {
        if (anchorableShown.Content is ViewModels.PaneViewModel pane)
            pane.IsVisible = true;
    }

    public bool BeforeInsertDocument(LayoutRoot layout, LayoutDocument anchorableToShow, ILayoutContainer destinationContainer)
        => false;

    public void AfterInsertDocument(LayoutRoot layout, LayoutDocument anchorableShown)
    {
    }
}
