using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WhTechGP.Application.Plugins;

/// <summary>
/// 插件清单（Plugins/plugins.json）。
/// 融合 WhTech的 PluginConfig.xml 思路，改用 JSON 持久化插件启用状态、加载顺序与诊断信息。
/// </summary>
public sealed class PluginCatalog
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public List<PluginCatalogEntry> Plugins { get; set; } = new();

    /// <summary>清单文件路径。</summary>
    [JsonIgnore]
    public string FilePath { get; set; } = "plugins.json";

    public static PluginCatalog Load(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                var json = File.ReadAllText(filePath);
                var catalog = JsonSerializer.Deserialize<PluginCatalog>(json, SerializerOptions);
                if (catalog is not null)
                {
                    catalog.FilePath = filePath;
                    return catalog;
                }
            }
        }
        catch
        {
            // 清单损坏时重建，避免应用无法启动
        }

        return new PluginCatalog { FilePath = filePath };
    }

    public void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, SerializerOptions));
        }
        catch
        {
            // 清单写入失败不影响运行
        }
    }

    public PluginCatalogEntry? Find(string pluginId)
        => Plugins.FirstOrDefault(p => string.Equals(p.Id, pluginId, StringComparison.OrdinalIgnoreCase));

    public PluginCatalogEntry GetOrAdd(PluginDescriptor descriptor)
    {
        var entry = Find(descriptor.Id);
        if (entry is not null)
        {
            entry.FileName = descriptor.FileName ?? entry.FileName;
            return entry;
        }

        entry = new PluginCatalogEntry
        {
            Id = descriptor.Id,
            FileName = descriptor.FileName,
            Enabled = true,
            LoadOrder = descriptor.LoadOrder,
        };
        Plugins.Add(entry);
        return entry;
    }
}

/// <summary>插件清单条目。</summary>
public sealed class PluginCatalogEntry
{
    public string Id { get; set; } = string.Empty;

    public string? FileName { get; set; }

    public bool Enabled { get; set; } = true;

    public int LoadOrder { get; set; } = 100;

    /// <summary>最近一次加载失败的信息。</summary>
    public string? LastError { get; set; }

    /// <summary>最近一次成功加载时间。</summary>
    public DateTime? LastLoadedAt { get; set; }
}
