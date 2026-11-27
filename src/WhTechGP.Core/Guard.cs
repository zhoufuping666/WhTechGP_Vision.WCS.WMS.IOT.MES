namespace WhTechGP.Core;

/// <summary>
/// 参数与状态断言。让服务入口的校验统一、简洁，错误信息稳定可读。
/// </summary>
public static class Guard
{
    public static T NotNull<T>(T? value, string parameterName) where T : class
        => value ?? throw new ArgumentNullException(parameterName);

    public static string NotNullOrWhiteSpace(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("参数不能为空。", parameterName);

        return value;
    }

    public static T InRange<T>(T value, T min, T max, string parameterName) where T : IComparable<T>
    {
        if (value.CompareTo(min) < 0 || value.CompareTo(max) > 0)
            throw new ArgumentOutOfRangeException(parameterName, $"取值需在 [{min}, {max}] 之间，实际为 {value}。");

        return value;
    }

    public static void IsTrue(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>业务规则断言（失败抛出可识别的业务异常）。</summary>
    public static void Against(bool condition, string message, string? code = null)
    {
        if (condition) throw new BusinessException(message, code);
    }
}

/// <summary>
/// 业务异常：与系统异常区分，UI 层可直接展示 <see cref="Message"/> 而无需暴露堆栈。
/// </summary>
public sealed class BusinessException : Exception
{
    public string? Code { get; }

    public BusinessException(string message, string? code = null, Exception? innerException = null)
        : base(message, innerException) => Code = code;
}
