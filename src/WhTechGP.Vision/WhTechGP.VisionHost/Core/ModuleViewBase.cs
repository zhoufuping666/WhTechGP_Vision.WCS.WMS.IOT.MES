using MahApps.Metro.Controls;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media.Imaging;
using VM.OpenCv;
using VM.Start.Common.Helper;
using VM.Start.Services;

namespace VM.Start.Core
{
    public class ModuleViewBase: MetroWindow
    {
        public ModuleViewBase()
        {
            this.WindowStartupLocation= WindowStartupLocation.CenterScreen;
            this.IsMinButtonEnabled= false;
            Loaded += OnLoaded;
        }

        /// <summary>
        /// 挂载平台主题资源。
        /// <para>
        /// 时机很关键：部分模块参数窗在 XAML 根部写了 <c>&lt;Window.Resources&gt;</c>，
        /// <c>InitializeComponent()</c> 会整体替换窗口的 <c>Resources</c> —— 构造函数里
        /// 合并进来的字典会被冲掉。因此内容落地后与 Loaded 时各挂一次，用 Contains 去重。
        /// </para>
        /// <para>
        /// 2026-11-23 修正：这里曾挂 <c>VisionPaneHost.FullResources</c>（面板用的完整字典），
        /// 但那份字典自带 HandyControl SkinDark + MahApps Dark.Purple，控件模板把参数窗
        /// 内容区渲染成深灰，而文字色又被 GP 语义色改成深色，于是「深灰底 + 深字」。
        /// 现改挂经裁剪的 <c>AttachThemeToWindow</c>（只含样式库、不含深色皮肤）。
        /// </para>
        /// </summary>
        private void ApplyPlatformTheme()
        {
            // 只补图标字体与 VM.Start 样式库；主题色沿应用级资源链取 GP 语义色。
            Vision.VisionPaneHost.AttachThemeToWindow(this);

            // 窗口自身底色与默认文字也显式对齐平台：MetroWindow 模板默认吃
            // MahApps.Brushes.ThemeBackground（Dark 主题下是 #252525）。
            // 局部值优先级高于样式 setter / 模板绑定，换肤时 SetResourceReference 会自动跟随。
            SetResourceReference(BackgroundProperty, "Gp.Brush.Page");
            SetResourceReference(ForegroundProperty, "Gp.Brush.TextPrimary");
            SetResourceReference(TextElement.ForegroundProperty, "Gp.Brush.TextPrimary");

            // MetroWindow 模板的「内容区」并不绘制 Window.Background（实测是透明的），
            // 只钉窗口自身背景远远不够：浅色主题下参数窗会透出后面的主窗口/桌面。
            // 内容根（通常是 Grid / Border）必须自己有一层不透明的平台页面底色。
            if (Content is FrameworkElement root)
            {
                if (root is Panel)
                    root.SetResourceReference(Panel.BackgroundProperty, "Gp.Brush.Page");
                else if (root is Border)
                    root.SetResourceReference(Border.BackgroundProperty, "Gp.Brush.Page");
                else if (root is System.Windows.Controls.Control)
                    root.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "Gp.Brush.Page");
            }
        }

        protected override void OnContentChanged(object oldContent, object newContent)
        {
            base.OnContentChanged(oldContent, newContent);
            ApplyPlatformTheme();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            ApplyPlatformTheme();
            if (ModuleBase == null) return;
            DataContext = ModuleBase;
            this.Title = ModuleBase.ModuleParam.ModuleName;
            //ModuleBaseBack = CloneObject.DeepCopy(ModuleBase);
            ModuleBase.Loaded();
        }

        #region Prop
        /// <summary>
        /// ui对应的module
        /// </summary>
        public ModuleBase ModuleBase { get; set; }

        /// <summary>
        /// 备份 取消的时候还原
        /// </summary>
        private ModuleBase ModuleBaseBack;

        [NonSerialized]
        public VMHWindowControl mWindowH;



        #endregion

        #region Method
        private void Cancel()
        {
            Project prj = Solution.Ins.GetProjectById(ModuleBaseBack.ModuleParam.ProjectID);
            prj.RecoverModuleObj(ModuleBaseBack);//还原
            this.Close();
        }
        public bool IsClosed { get; set; } = true;

        protected override void OnClosing(CancelEventArgs e)
        {
            if (ModuleBase != null && ModuleBase.ClosedView)
            {
                ModuleBase.ModuleView = null;
                return;
            }
            e.Cancel = true;  // cancels the window close
            IsClosed = true;
            this.Hide();      // Programmatically hides the window
        }
        protected override void OnActivated(EventArgs e)
        {
            IsClosed = false;
            base.OnActivated(e);
        }
        #endregion
    }
}