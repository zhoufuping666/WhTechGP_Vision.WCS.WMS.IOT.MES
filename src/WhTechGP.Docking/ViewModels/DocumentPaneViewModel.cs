namespace WhTechGP.Docking.ViewModels;

/// <summary>
/// 文档型面板：以标签页形式停靠在中央文档区。
/// </summary>
public class DocumentPaneViewModel : PaneViewModel
{
    public DocumentPaneViewModel()
    {
    }

    public DocumentPaneViewModel(string contentId, string title) : base(contentId, title)
    {
    }
}
