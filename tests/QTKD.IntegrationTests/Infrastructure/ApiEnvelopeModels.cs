using System.Text.Json.Serialization;

namespace QTKD.IntegrationTests.Infrastructure;

// Mô hình giải mã phản hồi thành công chuẩn ApiResponse<T> của QTKD.Api
public sealed record TestApiResponse<T>(
    [property: JsonPropertyName("success")] bool Success,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("data")] T? Data,
    [property: JsonPropertyName("traceId")] string TraceId);

// Mô hình giải mã phản hồi lỗi chuẩn ApiErrorResponse của QTKD.Api
public sealed record TestApiErrorResponse(
    [property: JsonPropertyName("success")] bool Success,
    [property: JsonPropertyName("error")] TestApiError? Error,
    [property: JsonPropertyName("traceId")] string TraceId);

public sealed record TestApiError(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("details")] IReadOnlyList<TestApiErrorDetail> Details);

public sealed record TestApiErrorDetail(
    [property: JsonPropertyName("field")] string Field,
    [property: JsonPropertyName("message")] string Message);
