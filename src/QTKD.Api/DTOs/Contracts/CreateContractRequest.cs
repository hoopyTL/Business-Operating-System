namespace QTKD.Api.DTOs.Contracts;

// Metadata tệp đính kèm tùy chọn gửi kèm lúc tạo hợp đồng
public sealed record ContractAttachmentInput(string FileName, string FileUrl);

// Dữ liệu đầu vào khi tạo hợp đồng mới (luôn khởi tạo ở trạng thái Draft)
public sealed record CreateContractRequest(
    string ContractNo,
    int CustomerId,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal TotalValue,
    string? PaymentTerms,
    string? ServiceTerms,
    IReadOnlyList<ContractAttachmentInput>? Attachments = null
);
