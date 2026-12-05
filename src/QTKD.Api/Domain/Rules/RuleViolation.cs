namespace QTKD.Api.Domain.Rules;

// Đại diện một vi phạm quy tắc nghiệp vụ ở tầng Domain (không phụ thuộc HTTP/EF Core)
public sealed record RuleViolation(string Field, string Code, string Message);
