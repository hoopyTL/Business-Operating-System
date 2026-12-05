using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QTKD.Api.Common;
using QTKD.Api.Exceptions;

namespace QTKD.Api.Middleware;

public sealed class GlobalExceptionMiddleware(
    RequestDelegate next,
    ILogger<GlobalExceptionMiddleware> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (AppException ex)
        {
            // 1. Xử lý các ngoại lệ nghiệp vụ / validation (400, 404, 409, 422)
            logger.LogWarning(
                "Handled application exception {ErrorCode} ({StatusCode}) for {Method} {Path}",
                ex.ErrorCode,
                ex.StatusCode,
                context.Request.Method,
                context.Request.Path);

            await WriteErrorAsync(context, ex.StatusCode, ex.ErrorCode, ex.Message, ex.Details);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pgEx)
        {
            // 2. Bắt lỗi ràng buộc từ PostgreSQL (trùng khóa unique, sai khóa ngoại) để không lộ lỗi SQL thô
            logger.LogWarning(
                "Database constraint exception {SqlState} ({Constraint}) for {Method} {Path}",
                pgEx.SqlState,
                pgEx.ConstraintName,
                context.Request.Method,
                context.Request.Path);

            var (statusCode, errorCode, message) = MapPostgresException(pgEx);
            await WriteErrorAsync(context, statusCode, errorCode, message);
        }
        catch (Exception ex)
        {
            // 3. Bắt các lỗi hệ thống không mong đợi và trả HTTP 500 an toàn kèm traceId
            logger.LogError(
                ex,
                "Unhandled exception for {Method} {Path}",
                context.Request.Method,
                context.Request.Path);

            await WriteErrorAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "INTERNAL_SERVER_ERROR",
                "An unexpected internal error occurred.");
        }
    }

    // Ánh xạ mã lỗi SQLState của PostgreSQL sang HTTP status và thông báo thân thiện
    private static (int StatusCode, string ErrorCode, string Message) MapPostgresException(PostgresException pgEx) =>
        pgEx.SqlState switch
        {
            PostgresErrorCodes.UniqueViolation => (
                StatusCodes.Status409Conflict,
                "RESOURCE_CONFLICT",
                "A record with the same unique key already exists."),
            PostgresErrorCodes.ForeignKeyViolation => (
                StatusCodes.Status422UnprocessableEntity,
                "INVALID_REFERENCE",
                "Referenced resource does not exist or cannot be removed."),
            _ => (
                StatusCodes.Status500InternalServerError,
                "DATABASE_ERROR",
                "A database error occurred while processing the request.")
        };

    private static async Task WriteErrorAsync(
        HttpContext context,
        int statusCode,
        string errorCode,
        string message,
        IReadOnlyList<ApiErrorDetail>? details = null)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";

        var payload = ApiErrorResponse.Create(errorCode, message, context.TraceIdentifier, details);
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOptions));
    }
}
