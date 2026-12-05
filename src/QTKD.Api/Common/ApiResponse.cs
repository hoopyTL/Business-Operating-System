namespace QTKD.Api.Common;

public sealed record ApiErrorDetail(string Field, string Message);

public sealed record ApiError(string Code, string Message, IReadOnlyList<ApiErrorDetail> Details);

public sealed record ApiResponse<T>(bool Success, string Message, T? Data, string TraceId);

// Tạo nhanh ApiResponse<T> giúp controller gọi gọn 
public static class ApiResponse
{
    public static ApiResponse<T> Ok<T>(T data, string message, string traceId) =>
        new(true, message, data, traceId);
}

public sealed record ApiErrorResponse(bool Success, ApiError Error, string TraceId)
{
    public static ApiErrorResponse Create(
        string code,
        string message,
        string traceId,
        IReadOnlyList<ApiErrorDetail>? details = null) =>
        new(false, new ApiError(code, message, details ?? []), traceId);
}
