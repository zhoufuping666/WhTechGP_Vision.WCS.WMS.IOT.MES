using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WhTechGP.Tools.VisionAtlas
{
    /// <summary>
    /// 图集清单。**这是图集与验证器之间唯一的契约**：
    /// 生成器写它，验证器只读它，测试用例里不许再写死一张图的尺寸/圆半径/码值。
    /// 否则换一张图就要改测试代码，图集就成了"一次性道具"。
    /// </summary>
    internal sealed class AtlasManifest
    {
        public int SchemaVersion { get; set; } = 1;
        public string GeneratedAt { get; set; }
        public string Generator { get; set; }
        public List<AtlasEntry> Images { get; set; } = new List<AtlasEntry>();
    }

    internal sealed class AtlasEntry
    {
        /// <summary>相对 testdata/vision-atlas 的路径。</summary>
        public string File { get; set; }

        /// <summary>资产类型：calibration / code / standard-part / matching / defect / preprocess / general。</summary>
        public string Kind { get; set; }

        public int Width { get; set; }
        public int Height { get; set; }
        public int Channels { get; set; }

        /// <summary>该图的用途说明（给人看的）。</summary>
        public string Purpose { get; set; }

        /// <summary>使用这张图的插件（工程名）。</summary>
        public List<string> UsedBy { get; set; } = new List<string>();

        /// <summary>预期结果（生成器写入，验证器断言）。数值用 invariant 字符串。</summary>
        public Dictionary<string, string> Facts { get; set; } = new Dictionary<string, string>();

        public double FactD(string key)
        {
            string v;
            if (!Facts.TryGetValue(key, out v))
                throw new KeyNotFoundException($"清单里 {File} 缺少数值事实 '{key}'");
            return double.Parse(v, CultureInfo.InvariantCulture);
        }

        public string FactS(string key)
        {
            string v;
            if (!Facts.TryGetValue(key, out v))
                throw new KeyNotFoundException($"清单里 {File} 缺少文本事实 '{key}'");
            return v;
        }

        public double[] FactDArr(string key)
        {
            return FactS(key)
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => double.Parse(s, CultureInfo.InvariantCulture))
                .ToArray();
        }

        public void Fact(string key, double value)
        {
            Facts[key] = value.ToString("0.####", CultureInfo.InvariantCulture);
        }

        public void Fact(string key, string value)
        {
            Facts[key] = value;
        }

        public void Fact(string key, IEnumerable<double> values)
        {
            Facts[key] = string.Join(",", values.Select(v => v.ToString("0.####", CultureInfo.InvariantCulture)));
        }
    }

    internal static class AtlasPaths
    {
        /// <summary>仓库根目录（含 WhTechGP.sln）。从可执行目录向上找。</summary>
        public static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            for (var i = 0; i < 10 && dir != null; i++, dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "WhTechGP.sln")))
                    return dir.FullName;
            }
            throw new InvalidOperationException("找不到仓库根目录（未发现 WhTechGP.sln），请从仓库内运行。");
        }

        public static string AtlasRoot()
        {
            return Path.Combine(RepoRoot(), "testdata", "vision-atlas");
        }

        public static string ManifestFile()
        {
            return Path.Combine(AtlasRoot(), "manifest.json");
        }
    }

    internal static class ManifestIo
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        public static void Save(AtlasManifest manifest, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonSerializer.Serialize(manifest, Options), new System.Text.UTF8Encoding(false));
        }

        public static AtlasManifest Load(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("未找到图集清单，请先执行 gen：" + path);

            return JsonSerializer.Deserialize<AtlasManifest>(File.ReadAllText(path), Options);
        }
    }
}
