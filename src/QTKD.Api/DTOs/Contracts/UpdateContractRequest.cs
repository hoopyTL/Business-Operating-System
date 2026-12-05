namespace QTKD.Api.DTOs.Contracts;

// Dữ liệu đầu vào khi cập nhật hợp đồng (chỉ cho phép ở Draft/RevisionRequested; không cho đổi trạng thái tắt)
public sealed record UpdateContractRequest(
    string ContractNo,
    int CustomerId,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal TotalValue,
    string? PaymentTerms,
    string? ServiceTerms,
    string? Status = null
);
