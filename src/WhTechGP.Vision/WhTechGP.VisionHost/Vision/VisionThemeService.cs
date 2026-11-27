using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using WhTechGP.Application.Models;

namespace VM.Start.Vision
{
    /// <summary>
    /// 视觉域主题适配：把 GP 平台的一键换肤真正映射到视觉界面。
    /// <para>
    /// 视觉视图（原版 VM.Start）建立在 MahApps 深色皮肤 + 深紫强调色之上：分组标题栏、
    /// 流程树、搜索框、工具条底色全部读 <c>MahApps.Brushes.*</c>。这些画刷原本只认
    /// <c>Dark.Purple</c> 一套值，于是 GP 换到浅色主题时视觉区仍是「一片黑 + 一块紫」，
    /// 与平台菜单、顶栏完全脱节。
    /// </para>
    /// <para>
    /// 做法：把这批 MahApps 画刷键重定向到一组「绑定到主题调色板的画刷」。画刷的
    /// <c>Color</c> 用 Binding 绑在 <see cref="VisionThemePalette"/> 上，换肤时只改调色板属性，
    /// 所有画刷（含被 <c>StaticResource</c> 提前抓走的实例）自动变色。
    /// </para>
    /// <para>
    /// 为什么不用「共享画刷 + 改 Color」：WPF 在把画刷放进资源字典后会把它
    /// <c>Freeze()</c>（实测 IsFrozen=True），此后改 Color 抛异常或无效果 —— 换肤只生效一次，
    /// 第二次切深浅主题时视觉区就停在旧配色上。带绑定关系的 Freezable 不会被冻结，
    /// 因此这是唯一可靠的「一处改色、全局生效」写法。
    /// </para>
    /// </summary>
    public static class VisionThemeService
    {
        /// <summary>当前是否深色主题。</summary>
        public static bool IsDark { get; private set; }

        /// <summary>当前强调色（= 平台菜单主色）。</summary>
        public static Color AccentColor { get; private set; } = Color.FromRgb(0x51, 0x2B, 0xD4);

        /// <summary>主题变化通知（视图可据此刷新自绘元素）。</summary>
        public static event Action? ThemeChangedForUi;

        private static readonly object SyncRoot = new();

        /// <summary>调色板：所有重定向画刷都绑在它上面。</summary>
        private static readonly VisionThemePalette PaletteSource = new();

        /// <summary>键 → 已插入资源字典的绑定画刷（同一实例写入所有层，保证 StaticResource 也跟随）。</summary>
        private static readonly Dictionary<string, SolidColorBrush> BoundBrushes =
            new(StringComparer.OrdinalIgnoreCase);

        /// <summary>已接入的资源层（面板完整字典 + 应用级字典）。弱引用，避免拖住被卸载的字典。</summary>
        private static readonly List<WeakReference<ResourceDictionary>> Layers = new();

        /// <summary>最近一次应用的主题（资源层晚到时用它重刷，避免退回兜底色）。</summary>
        private static ThemeDefinition? _lastTheme;

        /// <summary>
        /// 视觉域使用的 MahApps 画刷键 → 调色板槽位名。
        /// <para>
        /// 只映射视觉界面实际引用到的键（XAML 与 Assets/Styles 里出现过的），
        /// 不做「全量 398 个键」的盲目重绘，避免误伤 MahApps 内部配色推导。
        /// </para>
        /// </summary>
        private static readonly Dictionary<string, string> KeyMap = new(StringComparer.OrdinalIgnoreCase)
        {
            // 强调色：工具箱分类条、分组标题栏、选中态 —— 与平台菜单同色。
            // 注意 Accent4：视觉界面里 20+ 处把它当「图标按钮 / 小标签的底色」用，
            // 上面压的是白色图标与白字。它必须是饱和色，映射成浅色调会让按钮变成
            // 一排空白方块（文字与图标全是白的，看不见）。
            ["MahApps.Brushes.Accent"] = nameof(VisionThemePalette.Primary),
            ["MahApps.Brushes.AccentBase"] = nameof(VisionThemePalette.Primary),
            // 选中态/悬停态的底色也必须是饱和主色：浅一档的 PrimaryHover 上面压白字，
            // 对比度只有 2.5:1（实测「系统参数」左侧选中选项卡几乎看不清）。
            ["MahApps.Brushes.Accent2"] = nameof(VisionThemePalette.Primary),
            ["MahApps.Brushes.Accent3"] = nameof(VisionThemePalette.PrimaryDark),
            ["MahApps.Brushes.Accent4"] = nameof(VisionThemePalette.Primary),
            ["MahApps.Brushes.Highlight"] = nameof(VisionThemePalette.RowHover),
            ["MahApps.Brushes.CheckmarkFill"] = nameof(VisionThemePalette.Primary),
            ["MahApps.Brushes.RightArrowFill"] = nameof(VisionThemePalette.TextSecondary),
            // 选中态文字（主色底上的字）：视觉域 Tab/按钮选中态统一引用
            ["Gp.Brush.OnPrimary"] = nameof(VisionThemePalette.OnPrimary),
            ["MahApps.Brushes.Selected.Foreground"] = nameof(VisionThemePalette.OnPrimary),

            // 表面色：流程树/工具条/输入框底 —— 深色主题不再是一块纯黑
            ["MahApps.Brushes.ThemeBackground"] = nameof(VisionThemePalette.Card),
            ["MahApps.Brushes.Control.Background"] = nameof(VisionThemePalette.Card),
            ["MahApps.Brushes.TextBox.Background"] = nameof(VisionThemePalette.Card),
            ["MahApps.Brushes.SubMenu.Background"] = nameof(VisionThemePalette.Card),
            ["MahApps.Brushes.Window.Background"] = nameof(VisionThemePalette.Page),
            // MahApps 的 MetroWindow 模板把「窗口内容区」画在 Flyout.Background 上（暗色 #2B2B2B）：
            // 不映射它，提示框/备注框就是「平台浅色界面里弹出一块黑窗」，和主题完全脱节。
            // 三个别名一并映射，覆盖不同 MahApps 版本/控件的键名差异。
            ["MahApps.Brushes.Flyout.Background"] = nameof(VisionThemePalette.Card),
            ["MahApps.Brushes.WindowBackground"] = nameof(VisionThemePalette.Card),
            ["MahApps.Brushes.MetroDialog.Background"] = nameof(VisionThemePalette.Card),
            ["MahApps.Brushes.Dialog.Background"] = nameof(VisionThemePalette.Card),
            // 老版本 MahApps 的画刷键名（无 MahApps.Brushes. 前缀）：MetroWindow 的窗口底
            // 就走 WindowBrush（#252525），提示框整片黑就是它——实测枚举资源确认。
            ["WindowBrush"] = nameof(VisionThemePalette.Card),
            ["WindowBackgroundBrush"] = nameof(VisionThemePalette.Page),
            ["ThemeBackgroundBrush"] = nameof(VisionThemePalette.Card),
            ["ControlBackgroundBrush"] = nameof(VisionThemePalette.Card),
            // 右键菜单/下拉菜单的底色同样写死在暗色上，跟着一起换，否则菜单是黑底黑字
            ["MahApps.Brushes.Menu.Background"] = nameof(VisionThemePalette.Card),
            ["MahApps.Brushes.ContextMenu.Background"] = nameof(VisionThemePalette.Card),
            ["MahApps.Brushes.MenuItem.Background"] = nameof(VisionThemePalette.Card),

            // 菜单文字：MahApps 的隐式 ContextMenu 样式把 Foreground 绑在 WPF 系统键
            // MenuTextBrush 上（实测反编译样式链确认），视觉域没有这个键 → 值落不下来，
            // 沿继承链拿到外壳的白字 → 浅色菜单白底白字，菜单项标题全部隐形。
            // 键名按 DynamicResource 原样写，插进资源层后 Foreground 立即取到主题文字色。
            ["MenuTextBrush"] = nameof(VisionThemePalette.TextPrimary),
            ["MenuBrush"] = nameof(VisionThemePalette.Card),

            // 菜单系的其余键（悬停/选中/对勾/分隔线），Dark.Purple 原值全部是暗色系
            ["MahApps.Brushes.MenuItem.BackgroundHighlighted"] = nameof(VisionThemePalette.RowHover),
            ["MahApps.Brushes.MenuItem.SelectionFill"] = nameof(VisionThemePalette.RowSelected),
            ["MahApps.Brushes.MenuItem.SelectionStroke"] = nameof(VisionThemePalette.RowSelected),
            ["MahApps.Brushes.Menu.Checkmark.Fill"] = nameof(VisionThemePalette.Primary),
            ["MahApps.Brushes.Menu.Checkmark.Background"] = nameof(VisionThemePalette.Card),
            ["MahApps.Brushes.Menu.ForegroundDisabled"] = nameof(VisionThemePalette.TextPlaceholder),
            ["MahApps.Brushes.MenuSeparator.Border"] = nameof(VisionThemePalette.Border),
            ["MahApps.Brushes.ContextMenu.Border"] = nameof(VisionThemePalette.Border),

            // 窗口标题：弹窗用 WindowStyle=SingleBorderWindow，MahApps 2.x 会把 GlowBrush /
            // NonActiveGlowBrush 写进 Windows DWM 标题栏与边框色（Win10/11）。
            // 原来写死 NonActiveGlowBrush=#CDFF0000：窗口一失活，标题栏整条变红，
            // 看起来像换了套红色主题。四个弹窗 XAML 已改绑 GP 语义色，这里再兜一层键映射。
            ["MahApps.Brushes.Window.Glow"] = nameof(VisionThemePalette.Primary),
            ["MahApps.Brushes.WindowTitle"] = nameof(VisionThemePalette.Card),
            ["MahApps.Brushes.WindowTitle.Foreground"] = nameof(VisionThemePalette.TextPrimary),
            ["MahApps.Brushes.WindowTitle.NonActive"] = nameof(VisionThemePalette.TextSecondary),
            // MetroWindow 右上角最小化/最大化/关闭按钮：原版按深色标题栏配了浅灰图标，
            // 换成平台浅色标题栏后几乎看不见。统一跟平台文字色走，悬停/按下用主色。
            ["MahApps.Brushes.WindowButtonForeground"] = nameof(VisionThemePalette.TextPrimary),
            ["MahApps.Brushes.WindowButtonForegroundMouseOver"] = nameof(VisionThemePalette.Primary),
            ["MahApps.Brushes.WindowButtonForegroundPressed"] = nameof(VisionThemePalette.PrimaryDark),
            ["MahApps.Brushes.WindowButtonForegroundDisabled"] = nameof(VisionThemePalette.TextPlaceholder),
            ["MahApps.Brushes.WindowButtonHoverBackground"] = nameof(VisionThemePalette.RowHover),
            ["MahApps.Brushes.WindowButtonDownBackground"] = nameof(VisionThemePalette.RowSelected),

            // 表格选中态：MahApps DataGrid 的选中行底/边框在 Dark.Purple 里全是暗色系，
            // 浅色主题下选中行是「黑块黑字」。
            ["MahApps.Brushes.DataGrid.Selection.Background"] = nameof(VisionThemePalette.RowSelected),
            ["MahApps.Brushes.DataGrid.Selection.Background.Inactive"] = nameof(VisionThemePalette.RowSelected),
            ["MahApps.Brushes.DataGrid.Selection.Background.MouseOver"] = nameof(VisionThemePalette.RowHover),
            ["MahApps.Brushes.DataGrid.Selection.Background.Disabled"] = nameof(VisionThemePalette.RowSelected),
            ["MahApps.Brushes.DataGrid.Selection.BorderBrush"] = nameof(VisionThemePalette.Primary),
            ["MahApps.Brushes.DataGrid.Selection.BorderBrush.Inactive"] = nameof(VisionThemePalette.Border),
            ["MahApps.Brushes.DataGrid.Selection.BorderBrush.Focus"] = nameof(VisionThemePalette.Primary),
            ["MahApps.Brushes.DataGrid.Selection.BorderBrush.Disabled"] = nameof(VisionThemePalette.Border),

            // 滑块：滚动条/滑杆的拖块在暗色皮肤里是浅灰白，浅色主题下白底白块 ——
            // 轴列表内容超高时用户看不到滚动条（即「没有下拉滑块」的直接原因）。
            ["MahApps.Brushes.Thumb"] = nameof(VisionThemePalette.BorderStrong),

            // HandyControl 暗色皮肤（SkinDark）的区域/边框/文字画刷：视觉域的 DataGrid 行底、
            // 滚动条拖块、控件默认底都读这些键，暗值在浅色主题下就是「黑行黑字 + 白底白滑块」。
            // HC 字典只随视觉资源层合并，映射不会影响 GP 平台自身页面。
            ["RegionBrush"] = nameof(VisionThemePalette.Card),
            ["SecondaryRegionBrush"] = nameof(VisionThemePalette.BorderStrong),
            ["ThirdlyRegionBrush"] = nameof(VisionThemePalette.BorderStrong),
            ["BorderBrush"] = nameof(VisionThemePalette.Border),
            ["SecondaryBorderBrush"] = nameof(VisionThemePalette.BorderStrong),
            ["DefaultBrush"] = nameof(VisionThemePalette.BorderStrong),
            ["DarkDefaultBrush"] = nameof(VisionThemePalette.Border),
            ["ThirdlyTextBrush"] = nameof(VisionThemePalette.TextSecondary),

            // HandyControl 的主色系：模块参数窗里的 GroupBox 标题条、实心按钮（更新位置/执行/取消）、
            // 选中态勾选标记都读这几支，原值是 SkinDark 自带的紫/蓝主色 —— 与平台主色不一致，
            // 弹窗看起来还是「另一个软件的窗口」。映射到平台主色后与顶栏、菜单、按钮同色。
            // 注意 PrimaryTextBrush 是「主色底上的文字」，必须落在 OnPrimary（白），不能落成深色。
            ["PrimaryBrush"] = nameof(VisionThemePalette.Primary),
            ["DarkPrimaryBrush"] = nameof(VisionThemePalette.PrimaryDark),
            ["LightPrimaryBrush"] = nameof(VisionThemePalette.PrimaryLight),
            ["AccentBrush"] = nameof(VisionThemePalette.Primary),
            ["PrimaryTextBrush"] = nameof(VisionThemePalette.OnPrimary),
            ["ForegroundBrush"] = nameof(VisionThemePalette.TextPrimary),
            ["SecondaryTextBrush"] = nameof(VisionThemePalette.TextRegular),

            // 文字色
            ["MahApps.Brushes.ThemeForeground"] = nameof(VisionThemePalette.TextPrimary),
            ["MahApps.Brushes.Text"] = nameof(VisionThemePalette.TextPrimary),
            ["MahApps.Brushes.TextBlock.FloatingMessage"] = nameof(VisionThemePalette.TextSecondary),
            // 禁用态蒙层是「底色」不是「文字色」：视觉按钮模板把它铺在按钮底上做灰化，
            // 映射成文字色会让禁用按钮变成一片灰蓝，看着像文字丢了。
            ["MahApps.Brushes.Control.Disabled"] = nameof(VisionThemePalette.Page),
            ["MahApps.Brushes.MenuItem.Foreground.Disabled"] = nameof(VisionThemePalette.TextPlaceholder),
            ["MahApps.Brushes.MenuItem.GlyphPanel.Disabled"] = nameof(VisionThemePalette.TextPlaceholder),

            // 描边
            ["MahApps.Brushes.TextBox.Border"] = nameof(VisionThemePalette.Border),
            ["MahApps.Brushes.TextBox.Border.Focus"] = nameof(VisionThemePalette.Primary),
            ["MahApps.Brushes.TextBox.Border.MouseOver"] = nameof(VisionThemePalette.BorderStrong),
            ["MahApps.Brushes.SubMenu.Border"] = nameof(VisionThemePalette.Border),
            ["MahApps.Brushes.TopMenuItem.PressedStroke"] = nameof(VisionThemePalette.Border),
            ["MahApps.Brushes.TopMenuItem.PressedFill"] = nameof(VisionThemePalette.RowSelected),

            // 灰阶：MahApps 用 Gray1(最深)…Gray9(最浅) 表示文字/分隔线
            ["MahApps.Brushes.Gray"] = nameof(VisionThemePalette.TextSecondary),
            ["MahApps.Brushes.Gray1"] = nameof(VisionThemePalette.TextPrimary),
            ["MahApps.Brushes.Gray2"] = nameof(VisionThemePalette.TextRegular),
            ["MahApps.Brushes.Gray3"] = nameof(VisionThemePalette.TextRegular),
            ["MahApps.Brushes.Gray4"] = nameof(VisionThemePalette.TextSecondary),
            ["MahApps.Brushes.Gray5"] = nameof(VisionThemePalette.BorderStrong),
            ["MahApps.Brushes.Gray6"] = nameof(VisionThemePalette.Border),
            ["MahApps.Brushes.Gray7"] = nameof(VisionThemePalette.Border),
            ["MahApps.Brushes.Gray8"] = nameof(VisionThemePalette.BorderLight),
            ["MahApps.Brushes.Gray9"] = nameof(VisionThemePalette.BorderLight),
            ["MahApps.Brushes.Gray10"] = nameof(VisionThemePalette.Card),
        };

        /// <summary>把 GP 主题应用到视觉域（换肤入口，由 VisionBridge 的主题通道调用）。</summary>
        public static void Apply(ThemeDefinition theme)
        {
            if (theme is null) return;

            _lastTheme = theme;
            IsDark = theme.IsDark;

            lock (SyncRoot)
            {
                var palette = BuildPalette(theme);
                AccentColor = palette.Primary;
                ApplyPalette(palette);
                ApplyDockTheme(IsDark);
            }

            ThemeChangedForUi?.Invoke();
        }

        /// <summary>
        /// 资源层接入：面板完整字典与应用级字典都注册进来，换肤时一并改写。
        /// 重复注册按引用去重。
        /// </summary>
        public static void RegisterDictionary(ResourceDictionary dictionary)
        {
            if (dictionary is null) return;

            lock (SyncRoot)
            {
                Layers.RemoveAll(r => !r.TryGetTarget(out _));
                if (Layers.Any(r => r.TryGetTarget(out var target) && ReferenceEquals(target, dictionary)))
                    return;

                Layers.Add(new WeakReference<ResourceDictionary>(dictionary));
                ApplyPalette(BuildPalette(_lastTheme));
            }
        }

        /// <summary>按当前主题重刷一遍（资源层晚于主题应用时调用）。</summary>
        public static void Refresh()
        {
            lock (SyncRoot) ApplyPalette(BuildPalette(_lastTheme));
        }

        /// <summary>
        /// 取 GP 语义色画刷。
        /// <para>
        /// 视觉域里原本按深色皮肤写死了日志级别配色（Lime / Yellow / Red），放到浅色主题上
        /// 要么刺眼、要么糊成一片。统一改成平台的语义色（成功/警告/危险）。
        /// </para>
        /// </summary>
        public static Brush SemanticBrush(string key, Brush fallback)
        {
            try
            {
                if (Application.Current?.TryFindResource(key) is Brush brush) return brush;
            }
            catch
            {
                // 换肤瞬间资源可能正在替换，取不到就用兜底色
            }
            return fallback;
        }

        /// <summary>信息/成功日志文字色。</summary>
        public static Brush LogInfoBrush => SemanticBrush("Gp.Brush.Success", Brushes.Green);

        /// <summary>警告日志文字色。</summary>
        public static Brush LogWarnBrush => SemanticBrush("Gp.Brush.Warning", Brushes.DarkOrange);

        /// <summary>错误/报警日志文字色。</summary>
        public static Brush LogErrorBrush => SemanticBrush("Gp.Brush.Danger", Brushes.Red);

        // ---------------------------------------------------------------- 内部

        /// <summary>
        /// 把调色板写进绑定的画刷（属性变更会自动刷新所有已插入字典的画刷），
        /// 再把「键 → 画刷」补进每一个已注册资源层。
        /// </summary>
        private static void ApplyPalette(VisionThemePalette palette)
        {
            Layers.RemoveAll(r => !r.TryGetTarget(out _));

            // 1) 先更新调色板：所有已存在的绑定画刷立即变色
            PaletteSource.CopyFrom(palette);

            // 2) 再把画刷补进各资源层（顶层条目优先于合并进来的 Dark.Purple / SkinDark）
            foreach (var pair in KeyMap)
            {
                var brush = GetBoundBrush(pair.Key, pair.Value);
                foreach (var reference in Layers)
                {
                    if (!reference.TryGetTarget(out var dictionary)) continue;
                    if (!ReferenceEquals(dictionary[pair.Key], brush)) dictionary[pair.Key] = brush;
                }
            }
        }

        /// <summary>取（或创建）绑定到调色板的画刷。绑定关系使其不会被 WPF 冻结。</summary>
        private static SolidColorBrush GetBoundBrush(string key, string slot)
        {
            if (BoundBrushes.TryGetValue(key, out var brush)) return brush;

            brush = new SolidColorBrush();
            BindingOperations.SetBinding(
                brush,
                SolidColorBrush.ColorProperty,
                new Binding(slot) { Source = PaletteSource, Mode = BindingMode.OneWay });
            BoundBrushes[key] = brush;
            return brush;
        }

        /// <summary>
        /// 取 GP 语义色。theme 为空时按当前 Resource 现值取（资源层注册后的刷新）。
        /// 全部取不到时用一套中性兜底色，保证界面不会因为换肤失败变成无色。
        /// </summary>
        private static VisionThemePalette BuildPalette(ThemeDefinition? theme)
        {
            var primary = theme is not null
                ? ReadColor("Gp.Brush.Primary", theme.PrimaryColor)
                : ReadColor("Gp.Color.Primary", Color.FromRgb(0x51, 0x2B, 0xD4));

            return new VisionThemePalette
            {
                Primary = primary,
                PrimaryHover = ReadColor("Gp.Brush.PrimaryHover", Lighten(primary, 0.15)),
                PrimaryDark = ReadColor("Gp.Brush.PrimaryDark", Darken(primary, 0.15)),
                PrimaryLight = ReadColor("Gp.Brush.PrimaryLight", Lighten(primary, 0.75)),
                // 主色底上的文字：新配色里电光青 / 青柠 / 薄荷 / 兰紫 / 冰莓这类亮强调色
                // 压白字对比度不足，平台已按主色亮度自动改成深色字，这里必须跟随，
                // 否则视觉域的工具栏按钮还是白字发虚。
                OnPrimary = ReadColor("Gp.Brush.OnPrimary", Colors.White),
                Page = ReadColor("Gp.Brush.Page", Color.FromRgb(0xF6, 0xF7, 0xF9)),
                Card = ReadColor("Gp.Brush.Card", Color.FromRgb(0xFF, 0xFF, 0xFF)),
                Border = ReadColor("Gp.Brush.Border", Color.FromRgb(0xEB, 0xEE, 0xF5)),
                BorderStrong = ReadColor("Gp.Brush.BorderStrong", Color.FromRgb(0xDC, 0xDF, 0xE6)),
                BorderLight = ReadColor("Gp.Brush.BorderLight", Color.FromRgb(0xF2, 0xF6, 0xFC)),
                TextPrimary = ReadColor("Gp.Brush.TextPrimary", Color.FromRgb(0x30, 0x31, 0x33)),
                TextRegular = ReadColor("Gp.Brush.TextRegular", Color.FromRgb(0x60, 0x62, 0x66)),
                TextSecondary = ReadColor("Gp.Brush.TextSecondary", Color.FromRgb(0x90, 0x93, 0x99)),
                TextPlaceholder = ReadColor("Gp.Brush.TextPlaceholder", Color.FromRgb(0xC0, 0xC4, 0xCC)),
                RowHover = ReadColor("Gp.Brush.RowHover", Color.FromRgb(0xF5, 0xF7, 0xFA)),
                RowSelected = ReadColor("Gp.Brush.RowSelected", Color.FromRgb(0xEC, 0xF5, 0xFF)),
            };
        }

        /// <summary>读取 Application 级语义色画刷；没有则用兜底色。</summary>
        private static Color ReadColor(string key, Color fallback)
        {
            try
            {
                if (Application.Current?.TryFindResource(key) is SolidColorBrush brush) return brush.Color;
                if (Application.Current?.TryFindResource(key) is Color color) return color;
            }
            catch
            {
                // 换肤过程中资源可能正在替换，取不到就用兜底色
            }
            return fallback;
        }

        /// <summary>
        /// 切换 AvalonDock 主题（视觉主界面 DockView + HMI 设计器 UIDesignView）：
        /// 深色=Vs2013DarkTheme，浅色=Vs2013LightTheme。动态替换，无需重建视图。
        /// </summary>
        private static void ApplyDockTheme(bool isDark)
        {
            try
            {
                var dock = VM.Start.Views.Dock.DockView.Ins;
                ApplyDockTheme(dock.dockManager, isDark);
            }
            catch
            {
                // 主题切换失败不影响视觉功能
            }
            try
            {
                // HMI 设计器：XAML 里不再写死主题；视图已打开时随换肤同步，未打开由构造函数对齐
                if (VM.Start.Views.UIDesignView.Ins is { } u)
                    ApplyDockTheme(u.uxDockingManager, isDark);
            }
            catch
            {
            }
        }

        private static void ApplyDockTheme(AvalonDock.DockingManager manager, bool isDark)
        {
            manager.Theme = isDark
                ? (AvalonDock.Themes.Theme)new AvalonDock.Themes.Vs2013DarkTheme()
                : new AvalonDock.Themes.Vs2013LightTheme();
        }

        /// <summary>按比例提亮。</summary>
        private static Color Lighten(Color color, double ratio) => Blend(color, Colors.White, ratio);

        /// <summary>按比例压暗。</summary>
        private static Color Darken(Color color, double ratio) => Blend(color, Colors.Black, ratio);

        private static Color Blend(Color from, Color to, double ratio)
        {
            static byte Mix(byte a, byte b, double r) => (byte)Math.Clamp(a + (b - a) * r, 0, 255);
            return Color.FromRgb(Mix(from.R, to.R, ratio), Mix(from.G, to.G, ratio), Mix(from.B, to.B, ratio));
        }
    }

    /// <summary>
    /// 视觉域调色板。实现 <see cref="INotifyPropertyChanged"/>：
    /// 绑定在它上面的画刷会在换肤时自动变色（绑定关系同时防止画刷被 WPF 冻结）。
    /// </summary>
    public sealed class VisionThemePalette : INotifyPropertyChanged
    {
        private Color _primary;
        private Color _primaryHover;
        private Color _primaryDark;
        private Color _primaryLight;
        private Color _onPrimary;
        private Color _page;
        private Color _card;
        private Color _border;
        private Color _borderStrong;
        private Color _borderLight;
        private Color _textPrimary;
        private Color _textRegular;
        private Color _textSecondary;
        private Color _textPlaceholder;
        private Color _rowHover;
        private Color _rowSelected;

        public Color Primary { get => _primary; set => Set(ref _primary, value); }
        public Color PrimaryHover { get => _primaryHover; set => Set(ref _primaryHover, value); }
        public Color PrimaryDark { get => _primaryDark; set => Set(ref _primaryDark, value); }
        public Color PrimaryLight { get => _primaryLight; set => Set(ref _primaryLight, value); }
        public Color OnPrimary { get => _onPrimary; set => Set(ref _onPrimary, value); }
        public Color Page { get => _page; set => Set(ref _page, value); }
        public Color Card { get => _card; set => Set(ref _card, value); }
        public Color Border { get => _border; set => Set(ref _border, value); }
        public Color BorderStrong { get => _borderStrong; set => Set(ref _borderStrong, value); }
        public Color BorderLight { get => _borderLight; set => Set(ref _borderLight, value); }
        public Color TextPrimary { get => _textPrimary; set => Set(ref _textPrimary, value); }
        public Color TextRegular { get => _textRegular; set => Set(ref _textRegular, value); }
        public Color TextSecondary { get => _textSecondary; set => Set(ref _textSecondary, value); }
        public Color TextPlaceholder { get => _textPlaceholder; set => Set(ref _textPlaceholder, value); }
        public Color RowHover { get => _rowHover; set => Set(ref _rowHover, value); }
        public Color RowSelected { get => _rowSelected; set => Set(ref _rowSelected, value); }

        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>把另一份调色板的值拷进来（逐项通知，画刷自动刷新）。</summary>
        public void CopyFrom(VisionThemePalette other)
        {
            if (other is null || ReferenceEquals(other, this)) return;
            Primary = other.Primary;
            PrimaryHover = other.PrimaryHover;
            PrimaryDark = other.PrimaryDark;
            PrimaryLight = other.PrimaryLight;
            OnPrimary = other.OnPrimary;
            Page = other.Page;
            Card = other.Card;
            Border = other.Border;
            BorderStrong = other.BorderStrong;
            BorderLight = other.BorderLight;
            TextPrimary = other.TextPrimary;
            TextRegular = other.TextRegular;
            TextSecondary = other.TextSecondary;
            TextPlaceholder = other.TextPlaceholder;
            RowHover = other.RowHover;
            RowSelected = other.RowSelected;
        }

        private void Set(ref Color field, Color value, [CallerMemberName] string? property = null)
        {
            if (field == value) return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }
    }
}
