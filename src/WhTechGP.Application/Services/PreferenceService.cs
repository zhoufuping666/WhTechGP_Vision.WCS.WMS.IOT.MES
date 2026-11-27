using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>
/// 本地偏好设置服务（主题 / 语言 / 字号 / 侧栏状态 / 最近打开等）。
/// <para>
/// 为什么不用数据库：主题和语言必须在**登录之前**就生效（登录窗口本身就要跟随上次选择），
/// 而此时数据库可能尚未连接，甚至现场根本没配好库。把外观偏好放本地 JSON 是唯一可靠的选择，
/// 同时也避免了「换个账号主题就变」的诡异体验。
/// </para>
/// 线程安全；写入采用「内存立即生效 + 后台延迟落盘」，避免拖动字号滑块时每帧写文件。
/// </summary>
public interface IPreferenceService
{
    /// <summary>读取偏好值，不存在时返回默认值。</summary>
    T Get<T>(string key, T defaultValue = default!);

    /// <summary>读取偏好值（字符串形式）。</summary>
    string? GetString(string key, string? defaultValue = null);

    /// <summary>写入偏好值并触发 <see cref="Changed"/>。</summary>
    void Set<T>(string key, T value);

    /// <summary>移除某项偏好。</summary>
    void Remove(string key);

    /// <summary>偏好变更事件（键名）。订阅者自行判断是否关心该键。</summary>
    event EventHandler<PreferenceChangedEventArgs>? Changed;

    /// <summary>立即落盘（正常退出时调用）。</summary>
    void Flush();

    /// <summary>偏好文件完整路径。</summary>
    string FilePath { get; }
}

public sealed class PreferenceChangedEventArgs : EventArgs
{
    public PreferenceChangedEventArgs(string key, string? oldValue, string? newValue)
    {
        Key = key;
        OldValue = oldValue;
        NewValue = newValue;
    }

    public string Key { get; }

    public string? OldValue { get; }

    public string? NewValue { get; }
}

public sealed class PreferenceService : IPreferenceService, IDisposable
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly ConcurrentDictionary<string, string?> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly ILogger<PreferenceService>? _logger;
    private readonly object _sync = new();
    private readonly Timer? _flushTimer;
    private bool _dirty;
    private bool _disposed;

    public PreferenceService(ILogger<PreferenceService>? logger = null, string? filePath = null)
    {
        _logger = logger;

        FilePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WhTechGP", "preferences.json");

        Load();

        // 延迟 400ms 合并写入，避免连续修改（如拖动滑块）造成频繁 IO
        _flushTimer = new Timer(_ => Flush(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public string FilePath { get; }

    public event EventHandler<PreferenceChangedEventArgs>? Changed;

    public T Get<T>(string key, T defaultValue = default!)
    {
        if (!_values.TryGetValue(key, out var raw) || raw is null)
            return defaultValue;

        try
        {
            var target = typeof(T);
            var underlying = Nullable.GetUnderlyingType(target) ?? target;

            if (underlying == typeof(string)) return (T)(object)raw;
            if (underlying == typeof(bool))
                return (T)(object)(raw == "1" || raw.Equals("true", StringComparison.OrdinalIgnoreCase));
            if (underlying.IsEnum) return (T)Enum.Parse(underlying, raw, true);

            return (T)Convert.ChangeType(raw, underlying, CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            _logger?.LogDebug(ex, "偏好 {Key} 反序列化失败，使用默认值", key);
            return defaultValue;
        }
    }

    public string? GetString(string key, string? defaultValue = null)
        => _values.TryGetValue(key, out var raw) ? raw : defaultValue;

    public void Set<T>(string key, T value)
    {
        var text = value is null
            ? null
            : value as string ?? Convert.ToString(value, CultureInfo.InvariantCulture);

        _values.TryGetValue(key, out var old);

        if (string.Equals(old, text, StringComparison.Ordinal))
            return;

        _values[key] = text;
        MarkDirty();

        Changed?.Invoke(this, new PreferenceChangedEventArgs(key, old, text));
    }

    public void Remove(string key)
    {
        if (!_values.TryRemove(key, out var old)) return;

        MarkDirty();
        Changed?.Invoke(this, new PreferenceChangedEventArgs(key, old, null));
    }

    public void Flush()
    {
        if (!_dirty) return;

        lock (_sync)
        {
            if (!_dirty) return;

            try
            {
                var dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var snapshot = _values.ToArray()
                    .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);

                // 先写临时文件再原子替换，避免写到一半断电导致偏好文件损坏
                var temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(snapshot, SerializerOptions));

                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(temp, FilePath);

                _dirty = false;
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "保存偏好文件失败：{Path}", FilePath);
            }
        }
    }

    private void MarkDirty()
    {
        _dirty = true;
        _flushTimer?.Change(400, Timeout.Infinite);
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return;

            var json = File.ReadAllText(FilePath);
            if (string.IsNullOrWhiteSpace(json)) return;

            var data = JsonSerializer.Deserialize<Dictionary<string, string?>>(json, SerializerOptions);
            if (data is null) return;

            foreach (var kv in data)
                _values[kv.Key] = kv.Value;
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "读取偏好文件失败，将使用默认值：{Path}", FilePath);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _flushTimer?.Dispose();
        Flush();
    }
}

/// <summary>
/// 偏好键常量。集中定义避免各处硬编码字符串拼写错误。
/// </summary>
public static class PreferenceKeys
{
    public const string ThemeKey = "ui.theme";
    public const string ThemePrimary = "ui.theme.primary";
    public const string ThemeSecondary = "ui.theme.secondary";
    public const string ThemeIsDark = "ui.theme.isDark";
    public const string FontScale = "ui.fontScale";
    public const string Language = "ui.language";
    public const string SidebarCollapsed = "ui.sidebar.collapsed";
    public const string SidebarWidth = "ui.sidebar.width";
    public const string LastUserName = "login.lastUserName";
    public const string RememberMe = "login.rememberMe";
    public const string LogRetentionDays = "logs.retentionDays";
}
