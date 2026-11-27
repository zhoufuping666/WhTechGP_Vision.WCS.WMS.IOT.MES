using System.Text;
using System.Text.Json;
using WhTechGP.Core.Localization;

// 多语言静态体检 CLI。给插件开发者用：改完 resx / XAML / ViewModel 后跑一遍，
// 不用启动程序、不用连数据库，直接知道有没有漏键、漏语言、裸键名。
//
//   dotnet run --project tools/WhTechGP.Tools.L10nAudit
//   dotnet run --project tools/WhTechGP.Tools.L10nAudit -- --root D:\Plugins\MyPlugin --json
//
// 退出码：0 = 无缺陷；1 = 发现漏键或键集不一致；2 = 运行异常。

var root = GetOption(args, "--root") ?? LocalizationAudit.FindRepositoryRoot(Environment.CurrentDirectory);
var jsonOutput = args.Contains("--json", StringComparer.OrdinalIgnoreCase);
var reportPath = GetOption(args, "--out");
var warningsAsErrors = args.Contains("--strict", StringComparer.OrdinalIgnoreCase);

try
{
    var result = LocalizationAudit.Scan(root);
    var text = jsonOutput ? JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }) : Format(result);

    Console.WriteLine(text);
    if (!string.IsNullOrWhiteSpace(reportPath))
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath))!);
        await File.WriteAllTextAsync(reportPath, text, Encoding.UTF8);
    }

    return result.HasErrors || (warningsAsErrors && result.SuspectSameText.Count > 0) ? 1 : 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"扫描失败：{ex.GetBaseException().Message}");
    return 2;
}

static string? GetOption(string[] args, string name)
{
    var index = Array.FindIndex(args, a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

static string Format(LocalizationAuditResult result)
{
    var sb = new StringBuilder();
    sb.AppendLine("WhTechGP 多语言静态体检");
    sb.AppendLine($"根目录：{result.RootPath}");
    sb.AppendLine($"扫描源码 {result.ScannedSourceFiles} 个，引用键 {result.ReferencedKeys} 个");
    foreach (var family in result.Families)
        sb.AppendLine($"  资源族 {family.Name}：{family.KeyCount} 键，语言 [{string.Join(", ", family.Cultures)}]");
    sb.AppendLine();

    sb.AppendLine($"=== 漏键（引用了但资源里没有）：{result.MissingReferences.Count} ===");
    foreach (var item in result.MissingReferences)
        sb.AppendLine($"  [缺失] {item.Key}  ←  {string.Join("; ", item.Places.Take(5))}");
    sb.AppendLine();

    sb.AppendLine($"=== 语言键集不一致：{result.KeySetMismatches.Count} ===");
    foreach (var item in result.KeySetMismatches)
    {
        sb.AppendLine($"  [{item.Family}/{item.Culture}] 缺 {item.Missing.Count} 键，多 {item.Extra.Count} 键");
        foreach (var key in item.Missing.Take(10)) sb.AppendLine($"      缺：{key}");
        foreach (var key in item.Extra.Take(10)) sb.AppendLine($"      多：{key}");
    }
    sb.AppendLine();

    sb.AppendLine($"=== 中英文案相同（需人工确认，专有名词除外）：{result.SuspectSameText.Count} ===");
    foreach (var item in result.SuspectSameText.Take(40))
        sb.AppendLine($"  [{item.Family}] {item.Key} = {item.Text}");
    sb.AppendLine();

    sb.AppendLine($"=== 资源里定义但源码未直接引用：{result.UnusedKeys.Count}（提示，不计失败）===");
    foreach (var key in result.UnusedKeys.Take(20)) sb.AppendLine($"  {key}");
    if (result.UnusedKeys.Count > 20) sb.AppendLine($"  ... 其余 {result.UnusedKeys.Count - 20} 项见 --json");
    sb.AppendLine();

    foreach (var warning in result.Warnings) sb.AppendLine($"[警告] {warning}");
    sb.AppendLine(result.HasErrors ? "结论：发现缺陷" : "结论：无缺陷");
    return sb.ToString();
}
