using System;
using System.Windows;
using System.Windows.Controls;

namespace VM.Start.Vision
{
    /// <summary>
    /// 视觉面板宿主：把视觉域的资源字典（<see cref="VisionResources.xaml"/>）合并到面板局部，
    /// 再承载 VM.Start 的单例视图（ToolView.Ins / ProcessView.Ins / VisionView.Ins …）。
    /// <para>
    /// 为什么不把视觉资源直接合到 Application 级就算完：
    /// 1) MahApps/HandyControl 的隐式样式会覆盖 GP 自身的 MaterialDesign 隐式样式，
    ///    全平台页面观感被视觉域劫持；
    /// 2) 视觉视图（原 MetroWindow 体系）依赖的 iconfont、Dark.Purple 等词条又必须能解析到。
    /// 折衷方案：Application 级只插「无隐式样式」的版本兜底（GP 词条优先），
    /// 面板局部用完整版本保证视觉视图所见即所得。
    /// </para>
    /// </summary>
    public class VisionPaneHost : ContentControl
    {
        private static ResourceDictionary? _fullResources;
        private static ResourceDictionary? _windowResources;

        /// <summary>
        /// 独立窗口（模块参数窗 / HMI 设计器弹窗）专用资源层。
        /// <para>
        /// 只能放图标字体与 VM.Start 样式库（Collection.xaml），<b>绝不能</b>把
        /// <see cref="FullResources"/> 挂到这类窗口上：FullResources 里含 HandyControl
        /// SkinDark 与 MahApps Dark.Purple，两套皮肤的控件模板把窗口内容区画成 #252525/
        /// #2B2B2B 的深灰；VisionThemeService 的键映射只覆盖画刷键，覆盖不到模板里的
        /// 写死色，于是窗口变成「深灰底 + GP 深字」——斑点分析参数窗反复反馈的正是这个。
        /// 视觉面板自带底板并在局部显式覆盖，才用 FullResources；独立窗口沿应用级
        /// VisionAppResources + 本字典即可解析所有 StaticResource，无需深色皮肤。
        /// </para>
        /// </summary>
        public static ResourceDictionary WindowResources
        {
            get
            {
                if (_windowResources is null)
                {
                    _windowResources = new ResourceDictionary
                    {
                        Source = new Uri("pack://application:,,,/VM.Start;component/Vision/VisionWindowResources.xaml"),
                    };
                    VisionThemeService.RegisterDictionary(_windowResources);
                }
                return _windowResources;
            }
        }

        /// <summary>完整视觉资源字典（含 MahApps 隐式样式），仅面板局部使用。</summary>
        public static ResourceDictionary FullResources
        {
            get
            {
                if (_fullResources is null)
                {
                    _fullResources = new ResourceDictionary
                    {
                        Source = new Uri("pack://application:,,,/VM.Start;component/Vision/VisionResources.xaml"),
                    };
                    // 把 Accent 画刷重定向到共享实例：GP 一键换肤时 VisionThemeService
                    // 改写共享画刷颜色，所有视觉面板的分组标题栏/按钮立即同步。
                    VisionThemeService.RegisterDictionary(_fullResources);
                }
                return _fullResources;
            }
        }

        public VisionPaneHost()
        {
            Resources.MergedDictionaries.Add(FullResources);

            // 每次打开视觉面板都按「当前登录用户」刷一遍权限开关（RightControl）。
            // 不能只依赖 Application.Activated：主窗口显示后可能长时间不再触发激活事件，
            // 而视觉视图的按钮 IsEnabled 绑的就是这些开关，晚一步下发就表现为「按钮点了没反应」。
            VisionPlugin.ApplyPermissionFromCurrentUser();
        }

        /// <summary>
        /// 给独立窗口（模块参数窗、HMI 选择轴/模块数据弹窗）挂上「无深色皮肤」的资源层。
        /// <para>
        /// 窗口级资源优先级高于 Application 级，挂错字典会直接把整窗染成深色。这里只合并
        /// <see cref="WindowResources"/>（图标字体 + VM.Start 样式），主题色由应用级
        /// VisionAppResources 经 VisionThemeService 重定向到 GP 语义色，窗口不会自带皮肤。
        /// </para>
        /// </summary>
        public static void AttachThemeToWindow(Window window)
        {
            if (window is null) return;

            var dictionaries = window.Resources.MergedDictionaries;
            var resources = WindowResources;
            if (dictionaries.Contains(resources)) return;

            dictionaries.Add(resources);
        }

        /// <summary>
        /// 给面板内容垫一层跟主题走的底板。
        /// <para>
        /// 视觉视图的根元素大多是透明的（原版靠 MetroWindow 的深色底承托），而宿主文档区底色是白的：
        /// 深色主题下就会出现「深色标签栏 + 白色页面」的割裂，深色主题的浅色文字压在白底上直接看不见。
        /// 注意不能用 <c>ContentControl.Background</c> —— 它的默认模板不绘制背景，必须套 Border。
        /// </para>
        /// </summary>
        private static Border WrapInBackdrop(object? content)
        {
            var border = new Border { Child = content as UIElement };
            border.SetResourceReference(Border.BackgroundProperty, "Gp.Brush.Page");
            return border;
        }

        /// <summary>
        /// 创建承载指定视觉视图的面板宿主。
        /// 视图构造异常时返回占位文本，保证停靠面板不因单个视图失败而空白。
        /// </summary>
        public static VisionPaneHost Wrap(Func<object?> contentFactory, string contentName, string? paneKey = null)
        {
            var host = new VisionPaneHost();
            try
            {
                var content = contentFactory();
                // 让 VisionPaneUserControl 里的 Close()/Hide() 知道要关哪个面板
                if (content is VisionPaneUserControl pane && !string.IsNullOrWhiteSpace(paneKey))
                    pane.PaneKey = paneKey;
                host.Content = WrapInBackdrop(content);
            }
            catch (Exception ex)
            {
                host.Content = WrapInBackdrop(new TextBlock
                {
                    Text = $"视觉面板「{contentName}」加载失败：{ex.Message}",
                    Margin = new Thickness(16),
                    TextWrapping = TextWrapping.Wrap,
                });
            }
            return host;
        }
    }
}
