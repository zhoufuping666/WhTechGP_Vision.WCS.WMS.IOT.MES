using System.ComponentModel;
using System.Windows.Controls;

namespace VM.Start.Vision
{
    /// <summary>
    /// 视觉功能页在 WhTechGP 平台内的承载基类。
    /// <para>
    /// 原版这些页面是独立的 <c>MetroWindow</c>，通过 ShowDialog/Show 弹出。
    /// 平台化后它们作为文档面板（TabPage）嵌进主窗口。为了做到「业务代码零改动」，
    /// 这里保留原页面里大量使用的 <c>this.Close()</c> / <c>this.Hide()</c> 语义：
    /// 关闭/隐藏的不再是孤立的窗口，而是承载它的 GP 面板。
    /// </para>
    /// </summary>
    public class VisionPaneUserControl : UserControl
    {
        /// <summary>面板关闭回调，由视觉插件在初始化时注入。</summary>
        public static System.Action<string>? PaneCloser { get; set; }

        /// <summary>
        /// 面板打开回调，由视觉插件在初始化时注入。参数是本页的具体类型，
        /// 插件据此映射到对应的 GP 面板 Key。
        /// </summary>
        public static System.Action<System.Type>? PaneOpener { get; set; }

        /// <summary>本页所在的 GP 面板 Key，由 <see cref="VisionPaneHost.Wrap"/> 写入。</summary>
        public string? PaneKey { get; set; }

        /// <summary>对应原 Window.Show()：打开/激活本页所在的 GP 面板。</summary>
        public void Show() => PaneOpener?.Invoke(GetType());

        /// <summary>对应原 Window.Activate()：同 Show()。</summary>
        public void Activate() => Show();

        /// <summary>
        /// 对应原 Window.ShowDialog()。平台里没有模态文档页，语义变为「打开并激活面板」，
        /// 返回 true 让原来检查对话框结果的代码继续走正常分支。
        /// </summary>
        public bool? ShowDialog()
        {
            Show();
            return true;
        }

        /// <summary>对应原 Window.Hide()：隐藏（关闭）所在面板。</summary>
        public void Hide()
        {
            if (!string.IsNullOrWhiteSpace(PaneKey))
                PaneCloser?.Invoke(PaneKey!);
        }

        /// <summary>对应原 Window.Close()：先走原页面的 OnClosing 保存/清理逻辑，再关闭面板。</summary>
        public void Close()
        {
            var e = new CancelEventArgs();
            OnClosing(e);
            // 原版 OnClosing 里大多已自行 this.Hide()（e.Cancel=true）；
            // 这里只在它没有自行处理时才关闭面板，避免重复。
            if (!e.Cancel) Hide();
        }

        /// <summary>
        /// 原 Window.OnClosing 的等价入口：派生类覆写后，业务逻辑（保存参数、停定时器、
        /// 发布 HardwareChangedEvent 等）一行都不用改。
        /// </summary>
        protected virtual void OnClosing(CancelEventArgs e)
        {
        }
    }
}
