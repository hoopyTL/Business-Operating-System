namespace QTKD.Api.DTOs.Contracts;

public record ContractAttachmentResponse(
    int Id,
    string FileName,
    string FileUrl,
    DateTime UploadedAt
);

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
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<ContractAttachmentResponse> Attachments
);
