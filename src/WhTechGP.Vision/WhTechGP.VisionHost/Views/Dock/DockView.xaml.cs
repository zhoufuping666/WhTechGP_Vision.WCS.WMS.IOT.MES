using AvalonDock.Layout;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using VM.Start.Common.Provide;
using VM.Start.Services;
using VM.Start.Vision;
using VM.Start.ViewModels;
using VM.Start.ViewModels.Dock;

namespace VM.Start.Views.Dock
{
    /// <summary>
    /// DockView.xaml 的交互逻辑
    /// </summary>
    public partial class DockView : UserControl
    {
        #region Singleton
        private static DockView _instance ;
        private DockView()
        {
            InitializeComponent();
            this.DataContext = DockViewModel.Ins;
        }

        public static DockView Ins
        {
            get 
            { 
                if (_instance == null)
                    _instance = new DockView();
                return _instance; 
            }
        }

        #endregion

        #region 顶部操作条（方案命令 + 急速模式）

        // 四个按钮与左侧菜单同源：统一走 VisionPlugin.Guard（含自动验证跳过 + 审计 + 异常兜底）。
        private void btnNewSolution_Click(object sender, RoutedEventArgs e)
            => VisionPlugin.Guard("新建方案", VisionHostRuntime.NewSolution, audit: true);

        private void btnOpenSolution_Click(object sender, RoutedEventArgs e)
            => VisionPlugin.Guard("打开方案", VisionHostRuntime.OpenSolution, audit: true);

        private void btnSaveSolution_Click(object sender, RoutedEventArgs e)
            => VisionPlugin.Guard("保存方案", VisionHostRuntime.SaveSolution, audit: true);

        private void btnQuickMode_Click(object sender, RoutedEventArgs e)
        {
            VisionPlugin.Guard("急速模式", VisionHostRuntime.ToggleQuickMode);
            RefreshQuickModeVisual();
            ProcessView.RefreshMainViewQuickMode();
        }

        /// <summary>
        /// 按全局 QuickMode 状态刷新火箭按钮：开=绿、关=平台主色（与原版配色约定一致）。
        /// 面板每次挂载时回显一次，避免切页后状态不同步。
        /// </summary>
        private void RefreshQuickModeVisual()
        {
            if (btnQuickMode is null) return;
            var enabled = Solution.Ins.QuickMode;
            System.Windows.Media.Brush Brush(string key, System.Windows.Media.Brush fallback)
                => TryFindResource(key) as System.Windows.Media.Brush ?? fallback;

            btnQuickMode.Background = enabled
                ? Brush("Gp.Brush.Success", System.Windows.Media.Brushes.LimeGreen)
                : Brush("Gp.Brush.Card", System.Windows.Media.Brushes.White);
            btnQuickMode.Foreground = enabled
                ? Brush("Gp.Brush.OnPrimary", System.Windows.Media.Brushes.White)
                : Brush("Gp.Brush.TextPrimary", System.Windows.Media.Brushes.Black);
            btnQuickMode.BorderBrush = enabled
                ? Brush("Gp.Brush.Success", System.Windows.Media.Brushes.LimeGreen)
                : Brush("Gp.Brush.Border", System.Windows.Media.Brushes.Gray);
            btnQuickMode.ToolTip = enabled ? "急速模式：开（点击关闭）" : "急速模式：关（点击开启）";
        }

        #endregion

    }
}