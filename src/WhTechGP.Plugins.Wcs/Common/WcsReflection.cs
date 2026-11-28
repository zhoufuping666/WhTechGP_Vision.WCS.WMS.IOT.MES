using System.Globalization;
using System.Reflection;

namespace WhTechGP.Plugins.Wcs.Common;

/// <summary>
/// 实体反射读写助手：按字段名取值/写值，并处理「字符串 ↔ 目标类型」的转换。
/// <para>
/// 为什么需要它：编辑弹窗绑定的是一张 <c>字段名 → 文本</c> 的表（见 <see cref="WcsEditViewModel"/>），
/// 而保存时要写回强类型实体。若在每个页面各写一遍转换，布尔/小数的处理迟早会不一致
/// （典型后果：复选框存成字符串 "True"/"1" 两种值混在库里）。
/// </para>
/// </summary>
internal static class WcsReflection
{
    private static readonly Dictionary<(Type, string), PropertyInfo?> Cache = new();

    public static PropertyInfo? Find(Type type, string property)
    {
        var key = (type, property);
        lock (Cache)
        {
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var info = type.GetProperty(property, BindingFlags.Public | BindingFlags.Instance);
            Cache[key] = info;
            return info;
        }
    }

    public static object? Get(object target, string property)
        => Find(target.GetType(), property)?.GetValue(target);

    public static string GetText(object target, string property)
    {
        var value = Get(target, property);
        return value switch
        {
            null => string.Empty,
            DateTime dt => dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            bool b => b ? "True" : "False",
            decimal d => d.ToString(CultureInfo.InvariantCulture),
            double d => d.ToString(CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty,
        };
    }

    public static void Set(object target, string property, object? value)
    {
        var info = Find(target.GetType(), property);
        if (info is null || !info.CanWrite) return;

        var target_type = Nullable.GetUnderlyingType(info.PropertyType) ?? info.PropertyType;

        if (value is null)
        {
            // 值类型不接受 null，写入默认值（int→0、bool→false、DateTime→MinValue）
            info.SetValue(target, info.PropertyType.IsValueType && Nullable.GetUnderlyingType(info.PropertyType) is null
                ? Activator.CreateInstance(target_type)
                : null);
            return;
        }

        if (target_type == typeof(string))
        {
            info.SetValue(target, value as string ?? value.ToString());
            return;
        }

        var text = value as string ?? Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        if (text.Length == 0)
        {
            info.SetValue(target, info.PropertyType.IsValueType && Nullable.GetUnderlyingType(info.PropertyType) is null
                ? Activator.CreateInstance(target_type)
                : null);
            return;
        }

        try
        {
            if (target_type == typeof(bool))
            {
                // 兼容 "True"/"true"/"1"/"是"/"Y"
                var normalized = text.Trim().ToLowerInvariant();
                var truthy = normalized is "true" or "1" or "yes" or "y" or "是" or "√" or "有";
                info.SetValue(target, truthy);
                return;
            }

            if (target_type == typeof(int))
            {
                info.SetValue(target, int.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var i) ? i : 0);
                return;
            }

            if (target_type == typeof(long))
            {
                info.SetValue(target, long.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var l) ? l : 0L);
                return;
            }

            if (target_type == typeof(decimal))
            {
                info.SetValue(target, decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var m) ? m : 0m);
                return;
            }

            if (target_type == typeof(double))
            {
                info.SetValue(target, double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : 0d);
                return;
            }

            if (target_type == typeof(DateTime))
            {
                info.SetValue(target, DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
                    ? dt
                    : DateTime.MinValue);
                return;
            }

            if (target_type.IsEnum)
            {
                info.SetValue(target, Enum.TryParse(target_type, text, ignoreCase: true, out var e)
                    ? e
                    : Activator.CreateInstance(target_type));
                return;
            }

            info.SetValue(target, Convert.ChangeType(text, target_type, CultureInfo.InvariantCulture));
        }
        catch
        {
            // 单个字段转换失败不应让整条记录保存失败——保持原值即可
        }
    }

    /// <summary>该属性是否为「字符串」类型（字符串字段空值要写 null 还是 ""）。</summary>
    public static bool IsString(Type type, string property)
        => Find(type, property)?.PropertyType == typeof(string);

    /// <summary>深拷贝一份实体（「复制新增」用：不复制主键与审计字段）。</summary>
    public static T Clone<T>(T source) where T : class
    {
        var target = Activator.CreateInstance<T>();
        foreach (var property in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanRead || !property.CanWrite) continue;
            if (property.Name is "Id" or "CreatedAt" or "CreatedBy" or "UpdatedAt" or "UpdatedBy" or "IsDeleted") continue;
            try
            {
                property.SetValue(target, property.GetValue(source));
            }
            catch
            {
                // 忽略只读/索引器等不可写属性
            }
        }

        return target;
    }
}
