using QTKD.Api.Common;

namespace QTKD.Api.Exceptions;

// Ngoại lệ nền mang theo HTTP status, mã lỗi nghiệp vụ và danh sách chi tiết lỗi
public abstract class AppException(int statusCode, string errorCode, string message,
                                   IReadOnlyList<ApiErrorDetail>? details = null)
    : Exception
(message)
{
    public int StatusCode { get; } = statusCode;
    public string ErrorCode { get; } = errorCode;
    public IReadOnlyList<ApiErrorDetail> Details { get; } = details ?? [];
}

// Lỗi dữ liệu đầu vào không hợp lệ (HTTP 400)
public sealed class ValidationException(string message, IReadOnlyList<ApiErrorDetail>? details = null,
                                        string errorCode = "VALIDATION_ERROR")
    : AppException
(StatusCodes.Status400BadRequest, errorCode, message, details);

// Lỗi không tìm thấy tài nguyên theo khóa định danh (HTTP 404)
public sealed class NotFoundException(string errorCode, string message) : AppException
(StatusCodes.Status404NotFound, errorCode, message);

// Lỗi xung đột trạng thái hoặc trùng khóa duy nhất (HTTP 409)
public sealed class ConflictException(string errorCode, string message, IReadOnlyList<ApiErrorDetail>? details = null)
    : AppException
(StatusCodes.Status409Conflict, errorCode, message, details);

// Lỗi vi phạm quy tắc nghiệp vụ như CTR-01, CTR-02, CTR-03 (HTTP 422)
public sealed class BusinessRuleException(string errorCode, string message,
                                          IReadOnlyList<ApiErrorDetail>? details = null)
    : AppException
(StatusCodes.Status422UnprocessableEntity, errorCode, message, details);
