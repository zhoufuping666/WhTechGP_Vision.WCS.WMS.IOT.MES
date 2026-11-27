using MahApps.Metro.Controls;
using System;
using System.Collections.Generic;
using System.ComponentModel;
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
using System.Windows.Shapes;
using VM.OpenCv;
using VM.Start.Common;
using VM.Start.Common.Enums;
using VM.Start.Core;
using VM.Start.Events;
using VM.Start.Models;
using VM.Start.Services;
using VM.Start.ViewModels;
using VM.Start.Vision;

namespace VM.Start.Views
{
    /// <summary>
    /// SystemParamView.xaml 的交互逻辑
    /// </summary>
    public partial class HardwareConfigView : VisionPaneUserControl
    {
        #region Singleton
        private static HardwareConfigView _instance = new HardwareConfigView();

        public HardwareConfigView()
        {
            InitializeComponent();
            this.DataContext = HardwareConfigViewModel.Ins;

            // WinForms PropertyGrid 吃不了 WPF 动态资源，Loaded 后按 GP 调色板赋色，换肤时跟随
            this.Loaded += (_, __) => ApplyPropertyGridTheme();
            VisionThemeService.ThemeChangedForUi += ApplyPropertyGridTheme;

        }

        /// <summary>把右侧 WinForms PropertyGrid（原硬编码 #FF252525 暗底白字）适配到 GP 主题。</summary>
        private void ApplyPropertyGridTheme()
        {
            if (propGrid == null) return;
            try
            {
                var card = GetThemeColor("Gp.Brush.Card", System.Drawing.Color.White);
                var page = GetThemeColor("Gp.Brush.Page", System.Drawing.Color.FromArgb(0xF6, 0xF7, 0xF9));
                var text = GetThemeColor("Gp.Brush.TextPrimary", System.Drawing.Color.FromArgb(0x30, 0x31, 0x33));
                var border = GetThemeColor("Gp.Brush.BorderStrong", System.Drawing.Color.FromArgb(0xDC, 0xDF, 0xE6));
                var hover = GetThemeColor("Gp.Brush.RowHover", System.Drawing.Color.FromArgb(0xF5, 0xF7, 0xFA));

                propGrid.BackColor = card;                 // 控件整体底（含选中行、帮助区外框）
                propGrid.ViewBackColor = card;             // 属性行区
                propGrid.ViewForeColor = text;             // 属性行文字
                propGrid.CategoryForeColor = text;         // 分类标题（仿真/备注）文字
                propGrid.HelpBackColor = page;             // 底部描述区底
                propGrid.HelpForeColor = text;             // 底部描述区文字
                propGrid.LineColor = border;               // 网格线
                // 选中行：WinForms PropertyGrid 无选中色公开属性，但 BackColor 已随主题，视觉可接受
            }
            catch
            {
                // 主题适配失败不影响配置功能
            }
        }

        private static System.Drawing.Color GetThemeColor(string key, System.Drawing.Color fallback)
        {
            if (System.Windows.Application.Current?.TryFindResource(key) is System.Windows.Media.SolidColorBrush b)
                return System.Drawing.Color.FromArgb(b.Color.A, b.Color.R, b.Color.G, b.Color.B);
            return fallback;
        }

        public static HardwareConfigView Ins
        {
            get { return _instance; }
            set { _instance = value; }
        }

        #endregion

        #region Prop
        #endregion

        #region Method

        public bool IsClosed { get; set; } = true;

        protected override void OnClosing(CancelEventArgs e)
        {
            EventMgrLib.EventMgr.Ins.GetEvent<HardwareChangedEvent>().Publish();
            e.Cancel = true;  // cancels the window close
            IsClosed = true;
            this.Hide();      // Programmatically hides the window
        }
        private void btnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }


        #endregion

        private void btnJogBak_MouseUp(object sender, MouseButtonEventArgs e)
        {
            var axis = HardwareConfigViewModel.Ins.SelectedAxis;
            if (axis == null) return;
            axis.Stop();
        }

        private void btnJogBak_MouseDown(object sender, MouseButtonEventArgs e)
        {
            var axis = HardwareConfigViewModel.Ins.SelectedAxis;
            if (axis == null) return;
            axis.MoveJog(eDirection.Negative, axis.JogVel);
        }

        private void btnEnable_Click(object sender, RoutedEventArgs e)
        {
            var axis = HardwareConfigViewModel.Ins.SelectedAxis;
            if (axis == null) return;
            if (axis.SvOn)
            {
                axis.Disable();
            }
            else
            {
                axis.Enable();
            }
        }

        private void btnJogFwd_MouseDown(object sender, MouseButtonEventArgs e)
        {
            var axis = HardwareConfigViewModel.Ins.SelectedAxis;
            if (axis == null) return;
            axis.MoveJog(eDirection.Positive, axis.JogVel);
        }

        private void btnJogFwd_MouseUp(object sender, MouseButtonEventArgs e)
        {
            var axis = HardwareConfigViewModel.Ins.SelectedAxis;
            if (axis == null) return;
            axis.Stop();
        }

        private void btnMove_Click(object sender, RoutedEventArgs e)
        {
            var axis = HardwareConfigViewModel.Ins.SelectedAxis;
            if (axis == null) return;
            if (axis.IsRelMove)
            {
                axis.MoveRel(axis.RunPos, axis.RunVel);
            }
            else
            {
                axis.MoveAbs(axis.RunPos, axis.RunVel);
            }
        }

        private void btnStop_Click(object sender, RoutedEventArgs e)
        {
            var axis = HardwareConfigViewModel.Ins.SelectedAxis;
            if (axis == null) return;
            axis.Stop();
        }

        private void btnHome_Click(object sender, RoutedEventArgs e)
        {
            var axis = HardwareConfigViewModel.Ins.SelectedAxis;
            if (axis == null) return;
            axis.Home();
        }

        private void ClearAlm(object sender, MouseButtonEventArgs e)
        {
            var axis = HardwareConfigViewModel.Ins.SelectedAxis;
            if (axis == null) return;
            axis.ClearAlm();
        }

        private void cmbMotionBrand_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbMotionBrand.SelectedIndex < 0) return;
            if (cmbMotionBrand.SelectedValue.ToString() == "正运动")
            {
                HardwareConfigViewModel.Ins.MotionTypes = new List<string>
                {
                    "ECI3428",
                    "ECI3828",
                    "ZMC408SCAN"
                };
            }
            cmbMotionType.ItemsSource = HardwareConfigViewModel.Ins.MotionTypes;
            cmbMotionType.SelectedIndex = 0;
        }

    }
}