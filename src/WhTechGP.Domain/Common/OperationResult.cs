namespace WhTechGP.Domain.Common;

/// <summary>
/// 通用操作结果，用于服务层返回成功/失败信息。
/// </summary>
public class OperationResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;

    public static OperationResult Ok(string message = "") => new() { Success = true, Message = message };
    public static OperationResult Fail(string message) => new() { Success = false, Message = message };

    public static OperationResult<T> Ok<T>(T data, string message = "") => new() { Success = true, Data = data, Message = message };
    public static OperationResult<T> Fail<T>(string message) => new() { Success = false, Message = message };
}

public class OperationResult<T> : OperationResult
{
    public T? Data { get; set; }
}
