namespace WhTechGP.Core;

/// <summary>
/// 平台统一操作结果（不可变）。
/// <para>
/// 相比旧版 <c>OperationResult</c>，本类型增加：错误码（便于 UI 国际化与程序分支）、
/// 异常携带、函数式组合（Map / Bind / Ensure / OnSuccess / OnFailure），
/// 让服务层不再靠 bool + string 传递失败原因，也不再到处抛异常做流程控制。
/// </para>
/// </summary>
public class Result
{
    private static readonly Result SharedSuccess = new(true, string.Empty, null, null);

    protected Result(bool isSuccess, string message, string? code, Exception? exception)
    {
        IsSuccess = isSuccess;
        Message = message;
        Code = code;
        Exception = exception;
    }

    /// <summary>是否成功。</summary>
    public bool IsSuccess { get; }

    /// <summary>是否失败。</summary>
    public bool IsFailure => !IsSuccess;

    /// <summary>提示/错误消息（面向用户，可直接展示）。</summary>
    public string Message { get; }

    /// <summary>错误码（面向程序：如 <c>Err.NotFound</c> / <c>Err.Duplicate</c>）。</summary>
    public string? Code { get; }

    /// <summary>导致失败的异常（可选）。</summary>
    public Exception? Exception { get; }

    public static Result Success() => SharedSuccess;

    public static Result Success(string message) => new(true, message, null, null);

    public static Result Failure(string message, string? code = null, Exception? exception = null)
        => new(false, message, code, exception);

    public static Result<T> Success<T>(T value, string message = "") => new(true, value, message, null, null);

    public static Result<T> Failure<T>(string message, string? code = null, Exception? exception = null)
        => new(false, default, message, code, exception);

    /// <summary>把可能抛出异常的操作包成 Result（避免 try/catch 污染调用方）。</summary>
    public static Result<T> Try<T>(Func<T> func, string? failureMessage = null)
    {
        try
        {
            return Success(func());
        }
        catch (Exception ex)
        {
            return Failure<T>(failureMessage ?? ex.Message, exception: ex);
        }
    }

    /// <summary>把可能抛出异常的异步操作包成 Result。</summary>
    public static async Task<Result<T>> TryAsync<T>(Func<Task<T>> func, string? failureMessage = null)
    {
        try
        {
            return Success(await func().ConfigureAwait(false));
        }
        catch (Exception ex)
        {
            return Failure<T>(failureMessage ?? ex.Message, exception: ex);
        }
    }

    /// <summary>失败时执行副作用（如写日志）。</summary>
    public Result OnFailure(Action<Result> action)
    {
        if (IsFailure) action(this);
        return this;
    }

    /// <summary>成功时执行副作用。</summary>
    public Result OnSuccess(Action action)
    {
        if (IsSuccess) action();
        return this;
    }

    public override string ToString() => IsSuccess ? $"OK {Message}" : $"FAIL [{Code}] {Message}";
}

/// <summary>带数据的操作结果。</summary>
public class Result<T> : Result
{
    internal Result(bool isSuccess, T? value, string message, string? code, Exception? exception)
        : base(isSuccess, message, code, exception)
    {
        Value = value;
    }

    /// <summary>成功时的数据；失败时为默认值。</summary>
    public T? Value { get; }

    /// <summary>成功且数据非空时返回数据，否则返回 fallback。</summary>
    public T ValueOrDefault(T fallback) => IsSuccess && Value is not null ? Value : fallback;

    /// <summary>数据转换（仅在成功时执行）。</summary>
    public Result<TOut> Map<TOut>(Func<T, TOut> map)
        => IsSuccess && Value is not null
            ? Success(map(Value))
            : Result.Failure<TOut>(Message, Code, Exception);

    /// <summary>链式组合（仅在成功时执行）。</summary>
    public Result<TOut> Bind<TOut>(Func<T, Result<TOut>> bind)
        => IsSuccess && Value is not null ? bind(Value) : Result.Failure<TOut>(Message, Code, Exception);

    /// <summary>条件校验，不满足则转为失败。</summary>
    public Result<T> Ensure(Func<T, bool> predicate, string message, string? code = null)
        => IsSuccess && Value is not null && !predicate(Value)
            ? Result.Failure<T>(message, code)
            : this;

    public Result<T> OnSuccess(Action<T> action)
    {
        if (IsSuccess && Value is not null) action(Value);
        return this;
    }

    public new Result<T> OnFailure(Action<Result> action)
    {
        if (IsFailure) action(this);
        return this;
    }
}

/// <summary>常用错误码常量（便于前后端/多语言统一映射）。</summary>
public static class ErrorCodes
{
    public const string None = "";
    public const string NotFound = "NotFound";
    public const string Duplicate = "Duplicate";
    public const string Validation = "Validation";
    public const string Unauthorized = "Unauthorized";
    public const string Forbidden = "Forbidden";
    public const string Conflict = "Conflict";
    public const string Timeout = "Timeout";
    public const string Offline = "Offline";
    public const string Device = "Device";
    public const string Unknown = "Unknown";
}
