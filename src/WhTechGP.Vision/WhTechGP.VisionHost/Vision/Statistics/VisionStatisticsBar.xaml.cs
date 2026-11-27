using System.Windows.Controls;

namespace VM.Start.Views.Statistics
{
    /// <summary>
    /// 视觉统计条（工作台顶部 / 统计看板共用）。
    /// <para>DataContext 由使用方提供：看板页用自己的 <c>VisionDashboardViewModel</c>，
    /// 工作台用 <see cref="Dashboard.VisionDashboardViewModel.Shared"/>，两处绑定属性完全一致。</para>
    /// </summary>
    public partial class VisionStatisticsBar : UserControl
    {
        public VisionStatisticsBar()
        {
            InitializeComponent();
        }
    }
}
