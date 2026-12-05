namespace QTKD.Api.DTOs.Contracts;

// Thông tin tóm tắt hợp đồng dùng cho danh sách GET /api/contracts
public sealed record ContractSummaryResponse(
    int Id,
    string ContractNo,
    int CustomerId,
    string CustomerCode,
    string CustomerName,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal TotalValue,
    string Status,
    DateTime? SubmittedAt,
    string? SubmissionKey,
    int AttachmentCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);
