using System.Windows;
using System.Windows.Controls;
using WhTechGP.Docking.ViewModels;

namespace WhTechGP.Docking;

/// <summary>
/// 面板样式选择器：文档型与可停靠面板使用不同的 AvalonDock 逻辑样式。
/// </summary>
public class PanesStyleSelector : StyleSelector
{
    /// <summary>可停靠面板样式。</summary>
    public Style? AnchorableStyle { get; set; }

    /// <summary>文档面板样式。</summary>
    public Style? DocumentStyle { get; set; }

    public override Style? SelectStyle(object item, DependencyObject container)
    {
        return item switch
        {
            AnchorablePaneViewModel => AnchorableStyle,
            DocumentPaneViewModel => DocumentStyle,
            _ => base.SelectStyle(item, container),
        };
    }
}
