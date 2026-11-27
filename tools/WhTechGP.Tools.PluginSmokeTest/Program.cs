// 插件系统冒烟测试：验证插件扫描、隔离加载、元数据读取、菜单/停靠面板贡献、
// 工作区面板创建与启用/禁用联动，无需启动主程序与数据库。
//
// 用法：dotnet run --project tools/WhTechGP.Tools.PluginSmokeTest
//      （可选参数：主程序输出目录路径）
using WhTechGP.Application;
using WhTechGP.Application.Plugins;
using WhTechGP.Application.Services;
using WhTechGP.Docking;
using WhTechGP.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// 指向主程序输出目录（需先构建 WhTechGP.Presentation）。
// 默认行为：从当前输出目录逐级向上查找仓库根目录，再定位 src/WhTechGP.Presentation/bin/Debug/net8.0-windows。
var appBase = args.Length > 0 ? args[0] : LocatePresentationOutput();

if (!Directory.Exists(appBase))
{
    Console.Error.WriteLine($"未找到 WhTechGP.Presentation 输出目录：{appBase}");
    Console.Error.WriteLine("请先执行 dotnet build，或通过参数显式指定输出目录路径。");
    return 1;
}

static string LocatePresentationOutput()
{
    var relative = Path.Combine("src", "WhTechGP.Presentation", "bin", "Debug", "net8.0-windows");
    var dir = new DirectoryInfo(AppContext.BaseDirectory);

    for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
    {
        var candidate = Path.Combine(dir.FullName, relative);
        if (Directory.Exists(candidate))
            return candidate;
    }

    return Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", relative);
}

var pluginPath = Path.Combine(appBase, "Plugins");

Console.WriteLine("=== GeneralPlatform 插件加载冒烟测试 ===");
Console.WriteLine($"插件目录：{pluginPath}  存在：{Directory.Exists(pluginPath)}");

var configuration = new ConfigurationBuilder()
    .SetBasePath(appBase)
    .AddJsonFile("appsettings.json", optional: true)
    .Build();

using var loggerFactory = LoggerFactory.Create(b => b.AddConsole().SetMinimumLevel(LogLevel.Warning));

var services = new ServiceCollection();
services.AddSingleton<IConfiguration>(configuration);
services.AddSingleton<ILoggerFactory>(loggerFactory);
services.AddLogging();
services.AddInfrastructure(configuration);
services.AddPlugins(pluginPath, loggerFactory);
services.AddApplication();

var provider = services.BuildServiceProvider();
var manager = provider.GetRequiredService<IPluginManager>();

Console.WriteLine($"\n发现插件 {manager.Plugins.Count} 个：");
foreach (var p in manager.Plugins)
{
    Console.WriteLine($"  - {p.Name} | id={p.Id} | v{p.Version} | 状态={p.State} | 顺序={p.LoadOrder} | 作者={p.Author}");
    if (!string.IsNullOrEmpty(p.Error))
        Console.WriteLine($"      错误：{p.Error}");
}

var menus = provider.GetServices<IMenuContributor>().ToList();
Console.WriteLine($"\n菜单贡献者：{menus.Count}");
foreach (var m in menus)
    foreach (var item in m.GetMenus())
        Console.WriteLine($"  - {item.Name} ({item.NameEn}) -> {item.WpfTypeName} [插件 {item.PluginId}]");

var docks = provider.GetServices<IDockContributor>().ToList();
Console.WriteLine($"\n停靠面板贡献者：{docks.Count}");
foreach (var d in docks)
    foreach (var pane in d.GetDockPanes())
        Console.WriteLine($"  - {pane.Title} ({pane.Key}) 类型={pane.Kind} 方位={pane.Side} 视图={pane.WpfTypeName}");

// 工作区：注册插件面板（WPF 元素创建需要 STA 线程）
RunOnSta(() =>
{
    // 模拟宿主应用资源（真实应用由 App.xaml 合并 Themes/Styles.xaml 提供）
    var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
    app.Resources["PageTitleStyle"] = new System.Windows.Style(typeof(System.Windows.Controls.TextBlock));
    app.Resources["CardStyle"] = new System.Windows.Style(typeof(System.Windows.Controls.Border));
    app.Resources["CaptionStyle"] = new System.Windows.Style(typeof(System.Windows.Controls.TextBlock));

    var workspace = provider.GetRequiredService<IWorkspaceService>();
    workspace.Initialize(Path.Combine(Path.GetTempPath(), "gp-dock-layout"));
    Console.WriteLine($"\n工作区面板数量：{workspace.Panes.Count}");
    foreach (var pane in workspace.Panes)
        Console.WriteLine($"  - [{pane.GetType().Name}] {pane.Title} (ContentId={pane.ContentId}, 内容={pane.Content?.GetType().Name ?? "<未创建>"})");

    Console.WriteLine($"布局文件：{workspace.LayoutFilePath}");

    var doc = workspace.OpenPane(new DockPaneDefinition
    {
        Key = "smoke.report",
        Title = "报表中心",
        WpfTypeName = "", // 平台化后不再内置业务插件视图
        Kind = DockPaneKind.Document,
    });
    Console.WriteLine($"打开文档页：{doc?.Title} / 内容={doc?.Content?.GetType().Name ?? "<null>"} / 文档数={workspace.Workspace.Documents.Count}");
});

// 启用/禁用联动
var target = manager.Plugins.FirstOrDefault(p => p.State == PluginState.Loaded);
if (target is not null)
{
    Console.WriteLine($"\n禁用插件：{target.Name}");
    manager.SetEnabled(target.Id, false);
    Console.WriteLine($"  状态={target.State}, IsEnabled={manager.IsEnabled(target.Id)}, 待重启={manager.RestartRequired}");
    manager.SetEnabled(target.Id, true);
    Console.WriteLine($"  重新启用后状态={target.State}, IsEnabled={manager.IsEnabled(target.Id)}");
}

Console.WriteLine("\n清单文件：" + Path.Combine(pluginPath, "plugins.json") + " 存在：" + File.Exists(Path.Combine(pluginPath, "plugins.json")));
Console.WriteLine("新插件扫描：" + string.Join(", ", manager.ScanNewPluginFiles()));
Console.WriteLine("\n=== 冒烟测试完成 ===");
return 0;

static void RunOnSta(Action action)
{
    var thread = new Thread(() => action());
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
}
