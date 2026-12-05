namespace QTKD.Api.DTOs.Pricing;

// Thông tin tóm tắt bảng giá dùng cho danh sách GET /api/pricelists
public sealed record PriceListResponse(
    int Id,
    string Name,
    int? CustomerId,
    string? CustomerName,
    int? ContractId,
    string? ContractNo,
    DateOnly EffectiveDate,
    DateOnly? EndDate,
    int ItemCount,
    DateTime CreatedAt
);
