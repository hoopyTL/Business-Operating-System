namespace QTKD.Api.DTOs.Contracts;

// Thông tin một tệp đính kèm thuộc hợp đồng
public record ContractAttachmentResponse(
    int Id,
    string FileName,
    string FileUrl,
    DateTime UploadedAt
);

// Thông tin chi tiết hợp đồng kèm khách hàng và danh sách tệp đính kèm
public record ContractDetailResponse(
    int Id,
    string ContractNo,
    int CustomerId,
    string CustomerCode,
    string CustomerName,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal TotalValue,
    string? PaymentTerms,
    string? ServiceTerms,
    string Status,
    DateTime? SubmittedAt,
    string? SubmissionKey,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<ContractAttachmentResponse> Attachments
);
