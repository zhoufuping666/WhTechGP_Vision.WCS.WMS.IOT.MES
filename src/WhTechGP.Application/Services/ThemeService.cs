using System.Globalization;
using System.Windows;
using System.Windows.Media;
using WhTechGP.Application.Models;
using MaterialDesignThemes.Wpf;

namespace WhTechGP.Application.Services;

/// <summary>
/// 界面主题服务：换肤、自定义配色、深色模式、字号缩放。
/// <para>
/// 设计要点：
/// 1) 主题选择持久化到本地偏好（<see cref="IPreferenceService"/>），登录窗口就能恢复上次外观；
/// 2) 主题集合可运行时扩展，插件可通过 <see cref="RegisterTheme"/> 贡献自己的配色；
/// 3) 字号缩放走「动态资源 + 根元素继承」，不改任何业务 XAML 即可整体放大，
///    满足工业现场触摸屏/远距离看板的实际需求；
/// 4) 对外暴露变更事件，便于其它模块跟随主题重绘。
/// </para>
/// </summary>
public interface IThemeService
{
    /// <summary>全部可用主题（内置 + 插件注册）。</summary>
    IReadOnlyList<ThemeDefinition> Themes { get; }

    ThemeDefinition CurrentTheme { get; }

    /// <summary>当前字号缩放比例（1.0 为标准）。</summary>
    double FontScale { get; }

    /// <summary>主题或配色发生变化（含字号）。</summary>
    event EventHandler? ThemeChanged;

    /// <summary>应用指定主题。</summary>
    void ApplyTheme(string key);

    /// <summary>切换深色 / 浅色，保留当前配色。</summary>
    void SetDarkMode(bool isDark);

    /// <summary>设置主色（写入当前主题并持久化）。</summary>
    void SetPrimaryColor(Color color);

    /// <summary>设置辅助色。</summary>
    void SetSecondaryColor(Color color);

    /// <summary>设置字号缩放（0.85 ~ 1.6）。</summary>
    void SetFontScale(double scale);

    /// <summary>注册一个主题（插件可用）。已存在同 Key 则覆盖。</summary>
    void RegisterTheme(ThemeDefinition theme);

    /// <summary>从偏好恢复上次外观，未配置时按系统深色模式自动选择。</summary>
    void Restore();
}

public class ThemeService : IThemeService
{
    private const double BaseFontSize = 14d;
    private const double MinFontScale = 0.85;
    private const double MaxFontScale = 1.6;

    /// <summary>首次启动的兜底主题：浅色环境用「冰白湖绿」，深色环境用「石墨电光青」。</summary>
    private const string DefaultLightThemeKey = "SnowAzure";
    private const string DefaultDarkThemeKey = "GraphiteCyan";

    private static readonly PaletteHelper PaletteHelper = new();

    // 主题没有自带底色 / 前景色时（插件自定义主题）用的中性兜底值
    private static readonly Color DefaultLightSurface = Color.FromRgb(0xF6, 0xF7, 0xF9);
    private static readonly Color DefaultDarkSurface = Color.FromRgb(0x17, 0x19, 0x1C);
    private static readonly Color DefaultLightInk = Color.FromRgb(0x30, 0x31, 0x33);
    private static readonly Color DefaultDarkInk = Color.FromRgb(0xE6, 0xE8, 0xEB);

    /// <summary>
    /// 主题自定义背景色的落点（MDIX 5.x 规范键名）。
    /// Background 为窗口/纸张底色，Card 为卡片表面色，ToolBar 为顶栏色。
    /// </summary>
    private static readonly string[] SurfaceKeys =
    {
        "MaterialDesign.Brush.Background",
        "MaterialDesign.Brush.Card.Background",
        "MaterialDesign.Brush.ToolBar.Background",
    };

    private readonly IPreferenceService _preferences;
    private readonly ILanguageService? _languageService;
    private readonly List<ThemeDefinition> _themes;

    private ThemeDefinition _currentTheme;
    private double _fontScale = 1.0;

    /// <summary>
    /// 当前主题<b>自带</b>的明暗（不受深色开关影响）。
    /// <para>
    /// 必须单独存一份：<see cref="ThemeDefinition.IsDark"/> 会被写成「当前实际生效的明暗」
    /// （深色开关拨到与主题原生相反时要如实反映给界面），一旦被覆盖，
    /// 推导表面色时就分不清「这是浅色主题，用户开了深色」还是「这是深色主题」，
    /// 结果就是深色开关于浅色主题完全失效。
    /// </para>
    /// </summary>
    private bool _themeNativeDark;

    public ThemeService(IPreferenceService preferences, ILanguageService? languageService = null)
    {
        _preferences = preferences;
        _languageService = languageService;
        _themes = CreateBuiltInThemes();
        _currentTheme = _themes[0];
        _themeNativeDark = _currentTheme.IsDark;

        LocalizeThemes();

        if (languageService is not null)
            languageService.LanguageChanged += (_, _) => LocalizeThemes();
    }

    /// <summary>
    /// 按当前语言刷新主题显示名。主题下拉框绑定的是 Name，
    /// 不刷新的话切换语言后主题名会一直停在启动时的语言。
    /// </summary>
    private void LocalizeThemes()
    {
        if (_languageService is null) return;

        foreach (var theme in _themes)
        {
            if (string.IsNullOrWhiteSpace(theme.NameKey)) continue;

            var localized = _languageService.GetStringOrNull(theme.NameKey!);
            if (!string.IsNullOrEmpty(localized)) theme.Name = localized!;
        }
    }

    public IReadOnlyList<ThemeDefinition> Themes => _themes;

    public ThemeDefinition CurrentTheme => _currentTheme;

    public double FontScale => _fontScale;

    public event EventHandler? ThemeChanged;

    // ---------------------------------------------------------------- 主题库

    /// <summary>
    /// 内置主题：10 组「中性底 + 清亮强调色」配色，替换掉原来的浅蓝 / VS / 暖砂那 9 套；
    /// 外加 1 套「雪白蔚蓝」= 蓝栏 + 白底（原「浅蓝」的经典后台外观，默认主题）。
    /// <para>
    /// 前 10 套的顺序与配色方案文档的 01~10 一致，下拉框里看到的就是文档里的编号顺序；
    /// 「雪白蔚蓝」排在最前，作为默认主题。
    /// 每组只给三个基准色（背景 / 前景 / 强调），其余语义色（卡片、描边、四级文字、
    /// 选中行、导航面）由 <see cref="ApplyGpPalette"/> 按这三个色推导 ——
    /// 这样各套主题天然是同一套设计语言，不会出现「某套主题的表格选中行是黑块」。
    /// </para>
    /// </summary>
    private static List<ThemeDefinition> CreateBuiltInThemes() => new()
    {
        // 默认：经典蓝栏 + 纯白内容区（Element 系后台的熟悉外观）。
        // 强调色比 #409EFF 略压深一档：白字压在 #409EFF 上只有 2.8:1，
        // 导航文字和主按钮都会发虚；#2E86DE 能到 3.7:1，色相仍是那一支天蓝。
        Create("SnowAzure", "雪白蔚蓝", "Snow Azure", isDark: false,
            accent: "#2E86DE", background: "#FFFFFF", foreground: "#26323B", accentNav: true),

        // 01 深色：实时检测 / 相机采集主界面
        Create("GraphiteCyan", "石墨电光青", "Graphite Cyan", isDark: true,
            accent: "#38D9E6", background: "#171C22", foreground: "#EAF2F5"),

        // 02 深色：算法调试 / ROI 编辑 / 工程师工作台
        Create("CoolLime", "冷灰青柠", "Cool Lime", isDark: true,
            accent: "#C4E85A", background: "#202427", foreground: "#F0F3E9"),

        // 03 浅色：参数配置 / 配方管理 / 办公环境
        Create("MistyIris", "雾白鸢尾", "Misty Iris", isDark: false,
            accent: "#6554C0", background: "#F3F5F8", foreground: "#26303B"),

        // 04 深色：设备监控 / 检测结果 / 趋势
        Create("CharcoalSky", "炭灰晴空", "Charcoal Sky", isDark: true,
            accent: "#66B5FF", background: "#1D2025", foreground: "#EDF1F7"),

        // 05 浅色：测量 / 标定 / 尺寸检测 / 数据表格（浅色首选）
        Create("IceJade", "冰白湖绿", "Ice Jade", isDark: false,
            accent: "#087F8C", background: "#F1F7F6", foreground: "#203638"),

        // 06 深色：视觉流程编辑器 / 多工具调试
        Create("InkOrchid", "墨灰兰花", "Ink Orchid", isDark: true,
            accent: "#C69AF4", background: "#211F26", foreground: "#F2EDF6"),

        // 07 浅色：追溯 / 报表 / 日志 / 生产管理
        Create("SilverCobalt", "银白钴蓝", "Silver Cobalt", isDark: false,
            accent: "#315FD6", background: "#F4F6FA", foreground: "#253044"),

        // 08 深色：正常运行监控 / 多相机工作区
        Create("TitanMint", "钛灰薄荷", "Titan Mint", isDark: true,
            accent: "#62DDB0", background: "#202625", foreground: "#ECF4F0"),

        // 09 深色：复判 / 图像归档 / 辅助工具页
        Create("NightBerry", "夜灰冰莓", "Night Berry", isDark: true,
            accent: "#E7A0D2", background: "#242127", foreground: "#F5EFF3"),

        // 10 浅色：综合视觉软件 / 检测配置
        Create("PorcelainPeacock", "瓷白孔雀", "Porcelain Peacock", isDark: false,
            accent: "#007F9E", background: "#F5F7F9", foreground: "#28343D"),
    };

    /// <summary>
    /// 按「强调色 + 底色 + 前景色」三件套构造主题。
    /// 辅助色取强调色向底色混合 —— 不引入第四种颜色，保持配色方案里
    /// 「一个清亮强调色 + 中性底」的约束。
    /// <paramref name="accentNav"/> = true 时导航面用强调色铺满（蓝栏白底）。
    /// </summary>
    private static ThemeDefinition Create(string key, string name, string nameEn, bool isDark,
        string accent, string background, string foreground, bool accentNav = false)
    {
        var primary = Hex(accent);
        var surface = Hex(background);

        return new ThemeDefinition
        {
            Key = key,
            NameKey = "Theme.Name." + key,
            Name = name,
            NameEn = nameEn,
            IsDark = isDark,
            PrimaryColor = primary,
            SecondaryColor = Blend(primary, surface, 0.38),
            BackgroundColor = surface,
            ForegroundColor = Hex(foreground),
            AccentNav = accentNav,
        };
    }

    private static Color Hex(string value)
        => (Color)ColorConverter.ConvertFromString(value)!;

    public void RegisterTheme(ThemeDefinition theme)
    {
        if (theme is null || string.IsNullOrWhiteSpace(theme.Key)) return;

        var index = _themes.FindIndex(t => string.Equals(t.Key, theme.Key, StringComparison.OrdinalIgnoreCase));
        if (index >= 0) _themes[index] = theme;
        else _themes.Add(theme);
    }

    // ---------------------------------------------------------------- 应用

    public void ApplyTheme(string key) => ApplyTheme(key, adoptThemeMode: true);

    /// <summary>
    /// 应用主题。
    /// <para>
    /// <paramref name="adoptThemeMode"/> = true 表示「用户在下拉框里选了这套主题」：
    /// 明暗状态取主题自带的 IsDark —— 选了「雾白鸢尾」就必须是浅色，
    /// 不能因为上次开过深色模式就被渲染成深色，否则主题名与画面自相矛盾。
    /// Restore 走 false（沿用上次实际的明暗状态），让手动切过的深色开关跨重启有效。
    /// </para>
    /// </summary>
    private void ApplyTheme(string key, bool adoptThemeMode)
    {
        var theme = FindTheme(key) ?? FindTheme(DefaultLightThemeKey) ?? _themes[0];

        // 用户自定义过的配色优先于主题自带配色，避免切主题丢失自己的品牌色
        var primary = ParseColor(_preferences.GetString(PreferenceKeys.ThemePrimary)) ?? theme.PrimaryColor;
        var secondary = ParseColor(_preferences.GetString(PreferenceKeys.ThemeSecondary)) ?? theme.SecondaryColor;

        var isDark = adoptThemeMode
            ? theme.IsDark
            : _preferences.GetString(PreferenceKeys.ThemeIsDark) is { } raw
                ? bool.TryParse(raw, out var d) ? d : theme.IsDark
                : theme.IsDark;

        _currentTheme = theme;
        _themeNativeDark = theme.IsDark;
        _currentTheme.PrimaryColor = primary;
        _currentTheme.SecondaryColor = secondary;
        _currentTheme.IsDark = isDark;

        _preferences.Set(PreferenceKeys.ThemeKey, theme.Key);
        _preferences.Set(PreferenceKeys.ThemeIsDark, isDark);

        ApplyToResources(theme, primary, secondary, isDark);
        ApplyFontScale(_fontScale);
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    private ThemeDefinition? FindTheme(string key)
        => _themes.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));

    public void SetDarkMode(bool isDark)
    {
        _currentTheme.IsDark = isDark;
        _preferences.Set(PreferenceKeys.ThemeIsDark, isDark);

        ApplyToResources(_currentTheme, _currentTheme.PrimaryColor, _currentTheme.SecondaryColor, isDark);
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetPrimaryColor(Color color)
    {
        _currentTheme.PrimaryColor = color;
        _preferences.Set(PreferenceKeys.ThemePrimary, ToHex(color));

        ApplyToResources(_currentTheme, color, _currentTheme.SecondaryColor, _currentTheme.IsDark);
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetSecondaryColor(Color color)
    {
        _currentTheme.SecondaryColor = color;
        _preferences.Set(PreferenceKeys.ThemeSecondary, ToHex(color));

        ApplyToResources(_currentTheme, _currentTheme.PrimaryColor, color, _currentTheme.IsDark);
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetFontScale(double scale)
    {
        var clamped = Math.Clamp(scale, MinFontScale, MaxFontScale);
        if (Math.Abs(clamped - _fontScale) < 0.001) return;

        _fontScale = clamped;
        _preferences.Set(PreferenceKeys.FontScale, clamped.ToString("0.00", CultureInfo.InvariantCulture));

        ApplyFontScale(clamped);
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Restore()
    {
        _fontScale = _preferences.Get(PreferenceKeys.FontScale, 1.0d);
        if (_fontScale <= 0) _fontScale = 1.0;

        var key = _preferences.GetString(PreferenceKeys.ThemeKey);

        // 首次启动：跟随系统深色模式
        if (string.IsNullOrWhiteSpace(key))
            key = SystemDarkMode() ? DefaultDarkThemeKey : DefaultLightThemeKey;

        // 旧版本存的是已下线的主题 Key（LightBlue / VsDark …）：FindTheme 找不到时
        // 自动落到默认浅色主题，不会白屏也不会报错。
        ApplyTheme(key!, adoptThemeMode: false);
    }

    // ---------------------------------------------------------------- 内部

    private void ApplyToResources(ThemeDefinition theme, Color primary, Color secondary, bool isDark)
    {
        var (surface, ink) = ResolveSurface(theme, isDark, _themeNativeDark);

        // 明暗状态以「实际表面」为准：主题底色是深色时就必须用深色盘，
        // 否则「深色开关关掉 + 主题底色仍为 #1E2723」会让文字退回浅盘，对比度只剩 2.5:1。
        var dark = IsDarkColor(surface);

        var mdTheme = Theme.Create(dark ? BaseTheme.Dark : BaseTheme.Light, primary, secondary);
        PaletteHelper.SetTheme(mdTheme);

        ApplyGpPalette(surface, ink, primary, dark, theme.AccentNav);
        ApplyBackgroundOverride(surface, dark);
    }

    /// <summary>
    /// 解析当前要渲染的表面色与文字基色。
    /// <para>
    /// 明暗状态与主题原生一致时直接用主题自带的底色 / 前景色（即配色方案文档里的原值）；
    /// 用户手动把深色开关拨到与主题原生相反时，按主题底色推导「反相」表面
    /// （只保留色相、亮度反过来），并配一个对比度足够的文字色 ——
    /// 这样 10 套主题各自都有一深一浅两种形态，深色开关不会变成摆设。
    /// </para>
    /// </summary>
    private static (Color Surface, Color Ink) ResolveSurface(ThemeDefinition theme, bool dark, bool nativeDark)
    {
        var background = theme.BackgroundColor ?? (nativeDark ? DefaultDarkSurface : DefaultLightSurface);
        var foreground = theme.ForegroundColor;

        if (dark == nativeDark)
            return (background, foreground ?? (dark ? DefaultDarkInk : DefaultLightInk));

        var inverted = dark
            ? Blend(background, Color.FromRgb(0x12, 0x15, 0x18), 0.90)
            : Blend(background, Colors.White, 0.90);

        return (inverted, IsDarkColor(inverted) ? DefaultDarkInk : DefaultLightInk);
    }

    /// <summary>
    /// 注入 WhTech设计令牌调色板。
    /// <para>
    /// 界面按《全业务管理平台 UI 设计文档》统一使用 <c>Gp.Brush.*</c> 这套语义色
    /// （页面底 / 卡片 / 边框 / 三级文本 / 顶栏 / 侧栏 / 表头 …）。
    /// 由主题服务在每次换肤时统一改写：页面与插件都只写 DynamicResource，
    /// 因此「换主题 / 切深色」不需要任何业务代码参与，也不会出现一半亮一半暗的残缺态。
    /// </para>
    /// <para>
    /// 内置主题只给「底 / 前景 / 强调」三个基准色，其余语义色全部由它们推导：
    /// 卡片 = 底向白提亮（浅色）或向白微提（深色），描边 = 底向前景混合一小段，
    /// 四级文字 = 前景向底混合不同比例，选中行 = 底向强调色调和。
    /// 这样换主题不会出现「页面换了、表格选中行还是旧的浅蓝」这类拼接感。
    /// 导航面另有一档 <c>accentNav</c>（蓝栏白底）走强调色铺满。
    /// </para>
    /// </summary>
    private static void ApplyGpPalette(Color surface, Color ink, Color primary, bool dark, bool accentNav = false)
    {
        var app = System.Windows.Application.Current;
        if (app is null) return;

        void Set(string key, Color color)
        {
            try
            {
                app.Resources[key] = new SolidColorBrush(color);
            }
            catch
            {
                // 换肤失败时保留 GpTheme.xaml 里的默认值，绝不因为换肤让界面变成无色
            }
        }

        void SetHex(string key, string hex)
        {
            try
            {
                app.Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
            }
            catch
            {
                // 同上：非法色值不覆盖默认值
            }
        }

        // ---- 表面：卡片比页面更"浮"一层（浅色提亮、深色微提） ----
        var card = dark ? Blend(surface, Colors.White, 0.05) : Blend(surface, Colors.White, 0.80);
        var rail = dark ? Blend(surface, Colors.White, 0.03) : Blend(surface, Colors.White, 0.50);

        // ---- 描边：由前景色往底色里掺，任何底色下都自动有层次 ----
        var border = Blend(surface, ink, 0.10);
        var borderStrong = Blend(surface, ink, 0.20);
        var borderLight = Blend(card, ink, 0.06);
        var splitter = Blend(surface, ink, 0.15);

        // ---- 四级文字：同一支前景色按比例淡出，不会出现"某个级别偏蓝" ----
        var textPrimary = ink;
        var textRegular = Blend(ink, surface, 0.16);
        var textSecondary = Blend(ink, surface, 0.40);
        var textPlaceholder = Blend(ink, surface, 0.58);

        // ---- 强调色家族 ----
        var primaryHover = dark ? Blend(primary, Colors.White, 0.16) : Blend(primary, Colors.Black, 0.12);
        var primaryDark = Blend(primary, Colors.Black, 0.22);
        var primaryLight = dark ? Blend(primary, surface, 0.82) : Blend(primary, Colors.White, 0.90);
        // 强调色当文字用时必须先过一遍对比度检查：浅色底上的 #C4E85A 这类亮色
        // 直接当文字几乎看不见，会自动压深到可读为止。
        var primaryText = ForSurface(primary, surface);

        // 主色底上的文字：亮强调色（青 / 青柠 / 薄荷 / 兰紫 / 冰莓）压白字对比度不足，
        // 自动改成深色字，否则按钮文字发虚。
        var onPrimary = Contrast(Colors.White, primary) >= 3.5
            ? Colors.White
            : Blend(primary, Colors.Black, 0.84);

        app.Resources["Gp.Color.Primary"] = primary;
        Set("Gp.Brush.Primary", primary);
        Set("Gp.Brush.PrimaryHover", primaryHover);
        Set("Gp.Brush.PrimaryDark", primaryDark);
        Set("Gp.Brush.PrimaryLight", primaryLight);
        Set("Gp.Brush.OnPrimary", onPrimary);
        Set("Gp.Brush.PrimaryText", primaryText);

        // ---- 语义色（成功 / 警告 / 危险 / 信息）----
        // 它们是状态语义，不跟主题色相走；只按深/浅盘换「文字色 + 淡底 + 描边」三件套。
        if (dark)
        {
            SetHex("Gp.Brush.Success", "#85CE61");
            SetHex("Gp.Brush.SuccessBg", "#1E2A1B");
            SetHex("Gp.Brush.SuccessBorder", "#2E4028");
            SetHex("Gp.Brush.Warning", "#EBB563");
            SetHex("Gp.Brush.WarningBg", "#2C2419");
            SetHex("Gp.Brush.WarningBorder", "#453A26");
            SetHex("Gp.Brush.Danger", "#F78989");
            SetHex("Gp.Brush.DangerBg", "#2E1E1E");
            SetHex("Gp.Brush.DangerBorder", "#472C2C");
            SetHex("Gp.Brush.Info", "#A3A6AD");
            SetHex("Gp.Brush.InfoBg", "#24272C");
            SetHex("Gp.Brush.InfoBorder", "#33373D");
        }
        else
        {
            SetHex("Gp.Brush.Success", "#67C23A");
            SetHex("Gp.Brush.SuccessBg", "#F0F9EB");
            SetHex("Gp.Brush.SuccessBorder", "#E1F3D8");
            SetHex("Gp.Brush.Warning", "#E6A23C");
            SetHex("Gp.Brush.WarningBg", "#FDF6EC");
            SetHex("Gp.Brush.WarningBorder", "#FAECD8");
            SetHex("Gp.Brush.Danger", "#F56C6C");
            SetHex("Gp.Brush.DangerBg", "#FEF0F0");
            SetHex("Gp.Brush.DangerBorder", "#FDE2E2");
            SetHex("Gp.Brush.Info", "#909399");
            SetHex("Gp.Brush.InfoBg", "#F4F4F5");
            SetHex("Gp.Brush.InfoBorder", "#E9E9EB");
        }

        // ---- 表面 ----
        Set("Gp.Brush.Page", surface);
        Set("Gp.Brush.Card", card);
        Set("Gp.Brush.TopBar", card);
        Set("Gp.Brush.Rail", rail);
        Set("Gp.Brush.StatusBar", card);
        Set("Gp.Brush.TagsBar", dark ? Blend(surface, primary, 0.18) : Blend(primary, Colors.White, 0.92));

        // ---- 描边 ----
        Set("Gp.Brush.Border", border);
        Set("Gp.Brush.BorderStrong", borderStrong);
        Set("Gp.Brush.BorderLight", borderLight);
        Set("Gp.Brush.Splitter", splitter);

        // ---- 文字 ----
        Set("Gp.Brush.TextPrimary", textPrimary);
        Set("Gp.Brush.TextRegular", textRegular);
        Set("Gp.Brush.TextSecondary", textSecondary);
        Set("Gp.Brush.TextPlaceholder", textPlaceholder);

        // ---- 表格 ----
        Set("Gp.Brush.TableHeader", dark ? Blend(surface, Colors.White, 0.06) : Blend(surface, ink, 0.03));
        Set("Gp.Brush.RowHover", Blend(surface, primary, dark ? 0.14 : 0.07));
        Set("Gp.Brush.RowSelected", Blend(surface, primary, dark ? 0.32 : 0.16));
        Set("Gp.Brush.RowAlt", Blend(card, ink, dark ? 0.04 : 0.02));

        // ---- 导航面（顶栏 + 左侧导轨 + 登录页左幅）----
        if (accentNav)
        {
            // 蓝栏白底：导航面直接用强调色铺满，文字转白。
            // 渐变两端都压深一档（而不是往白里提亮），否则浅蓝箭头上的白字只有 2:1，
            // 顶栏右侧的「刷屏 / 偏好 / 退出」几乎看不见。
            try
            {
                var navFrom = Blend(primary, Colors.Black, dark ? 0.42 : 0.18);
                var navTo = Blend(primary, dark ? Colors.Black : Colors.White, dark ? 0.24 : 0.05);
                app.Resources["Gp.Brush.Nav"] = DiagonalGradient(navFrom, navTo);
            }
            catch
            {
                // 推导失败就保留 GpTheme.xaml 里那份默认渐变
            }

            Set("Gp.Brush.NavText", Colors.White);
            SetHex("Gp.Brush.NavTextMuted", "#D9FFFFFF");
            SetHex("Gp.Brush.NavPlaceholder", "#A6FFFFFF");
            SetHex("Gp.Brush.NavHover", "#24FFFFFF");
            SetHex("Gp.Brush.NavActive", "#3DFFFFFF");
            SetHex("Gp.Brush.NavLine", "#2EFFFFFF");
            SetHex("Gp.Brush.NavField", "#24FFFFFF");
            return;
        }

        // 配色方案的核心是「中性底 + 一个清亮强调色」，所以导航面用主题底色，
        // 只掺一点强调色做渐变；不再从主色推导整块饱和渐变（那会把青柠 / 冰莓
        // 这类强调色放大成一大片彩色，正是文档明确要避免的）。
        // 文字色随之取自前景色，深浅两种底色下都读得清。
        try
        {
            var navFrom = Blend(surface, ink, 0.03);
            var navTo = Blend(surface, primary, dark ? 0.10 : 0.06);
            app.Resources["Gp.Brush.Nav"] = DiagonalGradient(navFrom, navTo);
        }
        catch
        {
            // 推导失败就保留 GpTheme.xaml 里那份默认渐变
        }

        Set("Gp.Brush.NavText", ink);
        Set("Gp.Brush.NavTextMuted", Blend(ink, surface, 0.42));
        Set("Gp.Brush.NavPlaceholder", Blend(ink, surface, 0.60));
        // 悬停/选中/分隔/输入框底：深色底用白蒙层，浅色底用黑蒙层，
        // 否则浅色导航面上的「白色 12% 蒙层」等于没画（点上去毫无反馈）。
        SetHex("Gp.Brush.NavHover", dark ? "#14FFFFFF" : "#0F000000");
        Set("Gp.Brush.NavActive", Blend(surface, primary, dark ? 0.28 : 0.14));
        SetHex("Gp.Brush.NavLine", dark ? "#33FFFFFF" : "#1A000000");
        SetHex("Gp.Brush.NavField", dark ? "#1FFFFFFF" : "#12000000");
    }

    /// <summary>按比例把两种颜色混合（ratio=0 取 a，ratio=1 取 b）。</summary>
    private static Color Blend(Color a, Color b, double ratio)
    {
        static byte Mix(byte x, byte y, double r) => (byte)Math.Clamp(x + (y - x) * r, 0, 255);
        return Color.FromRgb(Mix(a.R, b.R, ratio), Mix(a.G, b.G, ratio), Mix(a.B, b.B, ratio));
    }

    /// <summary>对角线性渐变画刷（导航底色：左上偏底、右下掺一点强调色）。</summary>
    private static System.Windows.Media.LinearGradientBrush DiagonalGradient(Color from, Color to)
    {
        var brush = new System.Windows.Media.LinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0, 0),
            EndPoint = new System.Windows.Point(1, 1),
        };
        brush.GradientStops.Add(new System.Windows.Media.GradientStop(from, 0));
        brush.GradientStops.Add(new System.Windows.Media.GradientStop(to, 1));
        return brush;
    }

    /// <summary>
    /// 覆写 MaterialDesign 的表面画刷：底色用主题背景色本身，卡片做一层提亮以形成层次。
    /// </summary>
    private static void ApplyBackgroundOverride(Color surface, bool dark)
    {
        var app = System.Windows.Application.Current;
        if (app is null) return;

        var card = dark ? Blend(surface, Colors.White, 0.05) : Blend(surface, Colors.White, 0.80);

        foreach (var key in SurfaceKeys)
            app.Resources[key] = new SolidColorBrush(surface);

        app.Resources["MaterialDesign.Brush.Card.Background"] = new SolidColorBrush(card);
    }

    private static void ApplyFontScale(double scale)
    {
        var app = System.Windows.Application.Current;
        if (app is null) return;

        // 完整字号档位一起缩放。业务 XAML 只引用 App*FontSize 令牌，
        // 不再写死数字——否则「放大字号」在写死的控件上会失效，
        // 对车间远距离看屏 / 触摸屏是实打实的功能缺陷。
        app.Resources["AppFontScale"] = scale;
        app.Resources["AppCaptionFontSize"] = 11d * scale;
        app.Resources["AppSmallFontSize"] = 12d * scale;
        app.Resources["AppBodyFontSize"] = 13d * scale;
        app.Resources["AppBaseFontSize"] = BaseFontSize * scale;
        app.Resources["AppSubTitleFontSize"] = 16d * scale;
        app.Resources["AppTitleFontSize"] = (BaseFontSize + 4) * scale;
        app.Resources["AppHeroFontSize"] = 22d * scale;
    }

    /// <summary>探测系统是否处于深色模式（Windows 10+ 应用主题设置）。</summary>
    private static bool SystemDarkMode()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");

            return key?.GetValue("AppsUseLightTheme") is 0;
        }
        catch
        {
            return false;
        }
    }

    private static Color? ParseColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;

        try
        {
            return (Color)ColorConverter.ConvertFromString(hex!);
        }
        catch
        {
            return null;
        }
    }

    private static string ToHex(Color color) => color.ToString(CultureInfo.InvariantCulture);

    /// <summary>按感知亮度判断是否为深色（用于自动选择表面的提亮/压暗方向）。</summary>
    private static bool IsDarkColor(Color color)
        => 0.299 * color.R + 0.587 * color.G + 0.114 * color.B < 128;

    /// <summary>WCAG 相对亮度。</summary>
    private static double RelativeLuminance(Color color)
    {
        static double Channel(byte v)
        {
            var s = v / 255d;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
    }

    /// <summary>WCAG 对比度（1 ~ 21）。</summary>
    private static double Contrast(Color a, Color b)
    {
        var la = RelativeLuminance(a);
        var lb = RelativeLuminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>
    /// 让一支颜色在指定底色上可读：对比度不足 3:1 时逐档往黑（浅底）或往白（深底）掺，
    /// 最多 12 档。主题里的强调色都偏亮，直接当文字用会在浅底上糊掉。
    /// </summary>
    private static Color ForSurface(Color color, Color surface)
    {
        var target = IsDarkColor(surface) ? Colors.White : Colors.Black;
        var result = color;

        for (var i = 0; i < 12 && Contrast(result, surface) < 3.2; i++)
            result = Blend(result, target, 0.12);

        return result;
    }
}
