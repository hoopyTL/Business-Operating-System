namespace QTKD.Api.DTOs.Pricing;

// Thông tin chi tiết bảng giá kèm danh sách các hạng mục đơn giá
public sealed record PriceListDetailResponse(
    int Id,
    string Name,
    int? CustomerId,
    string? CustomerName,
    int? ContractId,
    string? ContractNo,
    DateOnly EffectiveDate,
    DateOnly? EndDate,
    DateTime CreatedAt,
    IReadOnlyList<PriceItemResponse> Items
);
