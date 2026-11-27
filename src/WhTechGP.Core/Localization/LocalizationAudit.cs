using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace WhTechGP.Core.Localization;

/// <summary>
/// 静态语言资源体检：不启动程序、不依赖数据库，直接扫描源码里的资源引用与 resx 键集。
/// <para>
/// 为什么需要静态扫描：WPFLocalizeExtension 取不到资源时不会抛异常，界面只显示
/// "Key: Xxx" 裸键名，编译期和绑定监听都发现不了。本扫描器把这类缺陷提前到构建期。
/// </para>
/// <para>
/// 「使用位置」不靠人工维护：扫描结果里每个键都带文件:行号，插件开发者不需要
/// 手填一张表的「使用位置」列——那是必然走散的第二份数据。
/// </para>
/// </summary>
public static class LocalizationAudit
{
    /// <summary>默认扫描选项。第三方控件源码与生成代码不参与扫描。</summary>
    public static LocalizationAuditOptions Default { get; } = new();

    /// <summary>
    /// 执行一次扫描。<paramref name="rootPath"/> 为仓库根（含 src 目录）或插件目录。
    /// </summary>
    public static LocalizationAuditResult Scan(string rootPath, LocalizationAuditOptions? options = null)
    {
        options ??= Default;
        if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
            throw new DirectoryNotFoundException($"扫描根目录不存在：{rootPath}");

        var result = new LocalizationAuditResult { RootPath = Path.GetFullPath(rootPath) };

        var resxFiles = EnumerateFiles(rootPath, options, "*.resx").ToList();
        var families = BuildFamilies(resxFiles, result);

        foreach (var family in families.Values.OrderBy(f => f.Name))
        {
            // 只有中性 + 至少一门语言才构成「语言包族」；插件里的强类型 Properties/Resources.resx
            // 只有单份文件，属于程序集资源契约，不参与多语言键集比对。
            if (family.Languages.Count == 0) continue;

            result.Families.Add(new FamilySummary(family.Name, family.Files.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList(),
                family.UnionKeys.Count));

            var baseline = family.NeutralKeys.Count > 0 ? family.NeutralKeys : family.UnionKeys;
            foreach (var (culture, keys) in family.Files.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                var missing = baseline.Except(keys, StringComparer.Ordinal).OrderBy(k => k).ToList();
                var extra = keys.Except(baseline, StringComparer.Ordinal).OrderBy(k => k).ToList();
                if (missing.Count > 0 || extra.Count > 0)
                    result.KeySetMismatches.Add(new KeySetMismatch(family.Name, culture, missing, extra));
            }

            CheckSameText(family, options, result);
        }

        // 资源全集：任何一族出现过的键都算「有定义」。视觉域允许 Vision. 前缀回退到历史键，
        // 因此按整键与剥前缀两种形式都收进全集。
        var allKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var family in families.Values)
        {
            foreach (var key in family.UnionKeys) allKeys.Add(key);
            if (family.Name.Equals("Resource", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var key in family.UnionKeys.Where(k => k.StartsWith(options.VisionPrefix, StringComparison.OrdinalIgnoreCase)))
                    allKeys.Add(key[options.VisionPrefix.Length..]);
            }
        }

        var references = new Dictionary<string, List<KeyReference>>(StringComparer.Ordinal);
        var sourceFiles = EnumerateFiles(rootPath, options, "*.cs", "*.xaml").ToList();
        result.ScannedSourceFiles = sourceFiles.Count;

        foreach (var file in sourceFiles)
        {
            string text;
            try { text = File.ReadAllText(file, Encoding.UTF8); }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }

            var clean = StripComments(text, file.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase));
            var lines = clean.Split('\n');
            var seenOnLine = new HashSet<string>(StringComparer.Ordinal);

            for (var lineIndex = 0; lineIndex < lines.Length; lineIndex++)
            {
                seenOnLine.Clear();
                var line = lines[lineIndex];
                var matches = file.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase)
                    ? MatchXaml(line)
                    : MatchCSharp(line);

                foreach (var key in matches)
                {
                    if (!seenOnLine.Add(key)) continue;
                    var relative = Path.GetRelativePath(result.RootPath, file).Replace('\\', '/');
                    if (!references.TryGetValue(key, out var list))
                        references[key] = list = new List<KeyReference>();
                    list.Add(new KeyReference(relative, lineIndex + 1));
                }
            }
        }

        result.ReferencedKeys = references.Count;
        foreach (var (key, places) in references.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            var reference = new KeyAudit(key, places);
            var direct = allKeys.Contains(key);
            var viaVisionPrefix = !direct && key.StartsWith(options.VisionPrefix, StringComparison.OrdinalIgnoreCase)
                                  && allKeys.Contains(key[options.VisionPrefix.Length..]);
            if (direct || viaVisionPrefix)
            {
                if (viaVisionPrefix) reference.ResolvedByPrefix = options.VisionPrefix;
                result.Resolved.Add(reference);
            }
            else
            {
                result.MissingReferences.Add(reference);
            }
        }

        var referenced = new HashSet<string>(references.Keys, StringComparer.Ordinal);
        foreach (var key in allKeys.OrderBy(k => k, StringComparer.Ordinal))
        {
            if (referenced.Contains(key) || references.Keys.Any(r =>
                    r.StartsWith(options.VisionPrefix, StringComparison.OrdinalIgnoreCase) &&
                    r[options.VisionPrefix.Length..].Equals(key, StringComparison.Ordinal)))
                continue;
            result.UnusedKeys.Add(key);
        }

        return result;
    }

    /// <summary>从当前目录向上找仓库根（含 WhTechGP.sln），找不到就用当前目录。</summary>
    public static string FindRepositoryRoot(string startPath)
    {
        var dir = Directory.Exists(startPath) ? new DirectoryInfo(startPath) : new DirectoryInfo(Path.GetDirectoryName(startPath) ?? ".");
        for (var current = dir; current is not null; current = current.Parent)
        {
            if (current.GetFiles("*.sln").Length > 0 || current.GetDirectories("src").Length > 0)
                return current.FullName;
        }
        return dir.FullName;
    }

    private static IEnumerable<string> EnumerateFiles(string root, LocalizationAuditOptions options, params string[] patterns)
    {
        var excluded = new HashSet<string>(options.ExcludedDirectoryNames, StringComparer.OrdinalIgnoreCase);
        var files = new List<string>();
        foreach (var pattern in patterns)
        {
            foreach (var file in Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(root, file);
                if (relative.Split(Path.DirectorySeparatorChar).Any(part => excluded.Contains(part))) continue;
                if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                    file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
                files.Add(file);
            }
        }
        return files.Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static Dictionary<string, ResourceFamily> BuildFamilies(List<string> resxFiles, LocalizationAuditResult result)
    {
        var families = new Dictionary<string, ResourceFamily>(StringComparer.OrdinalIgnoreCase);
        var culturePattern = new Regex(@"^[A-Za-z]{2,3}(?:-[A-Za-z]{2,4})?$", RegexOptions.Compiled);

        foreach (var file in resxFiles)
        {
            var stem = Path.GetFileNameWithoutExtension(file);
            string familyName, culture;
            var dot = stem.LastIndexOf('.');
            if (dot > 0 && culturePattern.IsMatch(stem[(dot + 1)..]))
            {
                familyName = stem[..dot];
                culture = stem[(dot + 1)..];
            }
            else
            {
                familyName = stem;
                culture = string.Empty;
            }

            if (!IsResourcePackageName(familyName)) continue;

            HashSet<string> keys;
            try
            {
                var document = XDocument.Load(file);
                keys = new HashSet<string>(document.Root?.Elements("data")
                    .Select(e => e.Attribute("name")?.Value)
                    .Where(v => !string.IsNullOrWhiteSpace(v))!, StringComparer.Ordinal);
            }
            catch (Exception ex) when (ex is IOException or System.Xml.XmlException or UnauthorizedAccessException)
            {
                result.Warnings.Add($"读取资源文件失败：{Path.GetFileName(file)} — {ex.Message}");
                continue;
            }

            if (!families.TryGetValue(familyName, out var family))
                families[familyName] = family = new ResourceFamily(familyName);
            family.Files[culture] = keys;
            family.ResxPaths[culture] = file;
            if (culture.Length == 0) family.NeutralKeys = keys;
            else family.Languages.Add(culture);
            foreach (var key in keys) family.UnionKeys.Add(key);
        }
        return families;
    }

    /// <summary>
    /// 只认约定命名的语言包：Strings / Resource / Resources(带语言后缀时)。
    /// 插件自有词包可叫任意名字，但只要带语言后缀（如 Messages.en-US.resx）也算。
    /// 单份的 Properties/Resources.resx 是强类型程序集资源，不是语言包。
    /// </summary>
    private static bool IsResourcePackageName(string familyName)
        => familyName.Equals("Strings", StringComparison.OrdinalIgnoreCase)
           || familyName.Equals("Resource", StringComparison.OrdinalIgnoreCase)
           || familyName.Equals("Resources", StringComparison.OrdinalIgnoreCase)
           || familyName.EndsWith("Strings", StringComparison.OrdinalIgnoreCase)
           || familyName.EndsWith("Resources", StringComparison.OrdinalIgnoreCase);

    private static void CheckSameText(ResourceFamily family, LocalizationAuditOptions options, LocalizationAuditResult result)
    {
        var zh = family.Files.FirstOrDefault(f => f.Key.Equals("zh-CN", StringComparison.OrdinalIgnoreCase) || f.Key.Equals("zh", StringComparison.OrdinalIgnoreCase));
        var en = family.Files.FirstOrDefault(f => f.Key.Equals("en-US", StringComparison.OrdinalIgnoreCase) || f.Key.Equals("en", StringComparison.OrdinalIgnoreCase));
        if (zh.Value is null || en.Value is null) return;

        var whiteList = new HashSet<string>(options.KnownSameTextKeys, StringComparer.OrdinalIgnoreCase);
        foreach (var key in zh.Value.Intersect(en.Value, StringComparer.Ordinal).OrderBy(k => k))
        {
            if (whiteList.Contains(key)) continue;
            var zhText = ReadValue(FindResx(family, zh.Key), key);
            var enText = ReadValue(FindResx(family, en.Key), key);
            if (string.IsNullOrWhiteSpace(zhText) || !string.Equals(zhText, enText, StringComparison.Ordinal)) continue;
            // 纯格式串（"{0}:{1}"）、纯数字（月份列）、纯代号（IO / OK / NG）不需要翻译，
            // 报出来只会淹没真正漏译的中文字段。
            var text = zhText.Trim();
            if (text.Length == 0 || text.StartsWith('{') || text.All(c => char.IsDigit(c) || c == ':' || c == '.' || c == ' '))
                continue;
            result.SuspectSameText.Add(new SameTextEntry(family.Name, key, text));
        }
    }

    private static string FindResx(ResourceFamily family, string culture)
        => family.ResxPaths.TryGetValue(culture, out var path) ? path : string.Empty;

    private static string? ReadValue(string path, string key)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try
        {
            var document = XDocument.Load(path);
            return document.Root?.Elements("data")
                .FirstOrDefault(e => string.Equals(e.Attribute("name")?.Value, key, StringComparison.Ordinal))
                ?.Element("value")?.Value;
        }
        catch { return null; }
    }

    private static IEnumerable<string> MatchXaml(string line)
    {
        // {lex:Loc Key=Common.Close} / {lex:Loc Common.Close} / lex:Loc Key="..."
        foreach (var pattern in XamlPatterns)
        {
            foreach (Match match in pattern.Matches(line))
            {
                var key = match.Groups["key"].Value.Trim();
                if (key.Length > 0 && key != "Key") yield return key;
            }
        }
    }

    private static IEnumerable<string> MatchCSharp(string line)
    {
        foreach (var pattern in CSharpPatterns)
        {
            foreach (Match match in pattern.Matches(line))
            {
                var key = match.Groups["key"].Value.Trim();
                if (key.Length > 0) yield return key;
            }
        }
    }

    private static readonly Regex[] XamlPatterns =
    {
        new(@"\{lex:Loc\s+(?:Key\s*=\s*)?""?(?<key>[A-Za-z_][A-Za-z0-9_.\-]*)""?\s*\}", RegexOptions.Compiled),
        new(@"lex:Loc\s+Key\s*=\s*""(?<key>[A-Za-z_][A-Za-z0-9_.\-]*)""", RegexOptions.Compiled),
    };

    private static readonly Regex[] CSharpPatterns =
    {
        // 平台约定的取词入口：_languageService.GetString("X") / languageService.GetString("X")
        new(@"(?:_languageService|languageService|LanguageService)\s*\.\s*GetString\s*\(\s*""(?<key>[^""]+)""", RegexOptions.Compiled),
        // ViewModel 里的私有帮助函数 L("X")；负向后顾排除 SerializationInfo.GetString("Name") 这类误报
        new(@"(?<![\w.])L\s*\(\s*""(?<key>[^""]+)""", RegexOptions.Compiled),
        new(@"(?<![\w.])GetString\s*\(\s*""(?<key>[^""]+)""", RegexOptions.Compiled),
    };

    /// <summary>剥掉注释但保留字符串字面量，避免注释里的示例键被当成真实引用。</summary>
    private static string StripComments(string source, bool isXaml)
    {
        if (isXaml)
            return Regex.Replace(source, @"<!--[\s\S]*?-->", m => new string(' ', m.Length));

        var sb = new StringBuilder(source.Length);
        var i = 0;
        while (i < source.Length)
        {
            var c = source[i];
            if (c == '/' && i + 1 < source.Length && source[i + 1] == '/')
            {
                while (i < source.Length && source[i] != '\n') { sb.Append(' '); i++; }
            }
            else if (c == '/' && i + 1 < source.Length && source[i + 1] == '*')
            {
                sb.Append("  "); i += 2;
                while (i < source.Length && !(source[i] == '*' && i + 1 < source.Length && source[i + 1] == '/'))
                { sb.Append(source[i] == '\n' ? '\n' : ' '); i++; }
                if (i < source.Length) { sb.Append("  "); i += 2; }
            }
            else if (c == '"')
            {
                sb.Append(c); i++;
                while (i < source.Length)
                {
                    var d = source[i];
                    sb.Append(d); i++;
                    if (d == '\\' && i < source.Length) { sb.Append(source[i]); i++; continue; }
                    if (d == '"') break;
                }
            }
            else
            {
                sb.Append(c); i++;
            }
        }
        return sb.ToString();
    }

    private sealed class ResourceFamily(string name)
    {
        public string Name { get; } = name;
        public Dictionary<string, HashSet<string>> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> ResxPaths { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Languages { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> UnionKeys { get; } = new(StringComparer.Ordinal);
        public HashSet<string> NeutralKeys { get; set; } = new(StringComparer.Ordinal);
    }
}

/// <summary>扫描选项。第三方控件源码默认排除，避免其序列化用 GetString 被误判为资源引用。</summary>
public sealed class LocalizationAuditOptions
{
    public IReadOnlyList<string> ExcludedDirectoryNames { get; set; } =
    [
        "bin", "obj", ".git", ".vs", "ICSharpCode.AvalonEdit", "OpenCvDotNet", "ICSharpCode.CodeCompletion"
    ];

    /// <summary>视觉域键前缀：XAML 写 Vision.Xxx，resx 可能只有历史键 Xxx。</summary>
    public string VisionPrefix { get; set; } = "Vision.";

    /// <summary>zh/en 相同但属于专有名词、无需翻译的键。</summary>
    public IReadOnlyList<string> KnownSameTextKeys { get; set; } =
    [
        "Common.MVVM", "Common.ID", "Vision.PLC.IP", "Vision.RGV", "Vision.Modbus.TCP",
        "Vision.OPC.UA", "Vision.S7.1200", "Vision.S7.1500", "Vision.RcsCarHandle",
        "MVVM", "ID", "PLC IP", "RGV", "Modbus TCP", "OPC UA", "S7-1200", "S7-1500", "RcsCarHandle",
        "IO", "OK", "NG", "TOP 10", "Class"
    ];
}

/// <summary>扫描结果。MissingReferences 是唯一算缺陷的一类，其余供开发者参考。</summary>
public sealed class LocalizationAuditResult
{
    public string RootPath { get; set; } = string.Empty;
    public int ScannedSourceFiles { get; set; }
    public int ReferencedKeys { get; set; }
    public List<FamilySummary> Families { get; } = [];
    public List<KeyAudit> Resolved { get; } = [];
    public List<KeyAudit> MissingReferences { get; } = [];
    public List<KeySetMismatch> KeySetMismatches { get; } = [];
    public List<SameTextEntry> SuspectSameText { get; } = [];
    public List<string> UnusedKeys { get; } = [];
    public List<string> Warnings { get; } = [];

    public bool HasErrors => MissingReferences.Count > 0 || KeySetMismatches.Count > 0;
}

public sealed record FamilySummary(string Name, IReadOnlyList<string> Cultures, int KeyCount);
public sealed record KeyReference(string File, int Line)
{
    public override string ToString() => $"{File}:{Line}";
}
public sealed record KeyAudit(string Key, IReadOnlyList<KeyReference> Places)
{
    public string ResolvedByPrefix { get; set; } = string.Empty;
}
public sealed record KeySetMismatch(string Family, string Culture, IReadOnlyList<string> Missing, IReadOnlyList<string> Extra);
public sealed record SameTextEntry(string Family, string Key, string Text);
