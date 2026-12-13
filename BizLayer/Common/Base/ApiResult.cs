namespace BizLayer.Common.Base;

public sealed record ApiResult<T>(
    bool Success,
    T? Data,
    string Message,
    string Code)
{
    public static ApiResult<T> Ok(T? data, string message = "Success", string code = "OK")
        => new(true, data, message, code);

    public static ApiResult<T> Fail(T? data, string message, string code)
        => new(false, data, message, code);
}
