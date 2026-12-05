namespace QTKD.Api.DTOs.Pricing;

// Dữ liệu đầu vào khi tạo mới bảng giá
public sealed record CreatePriceListRequest(
    string Name,
    int? CustomerId,
    int? ContractId,
    DateOnly EffectiveDate,
    DateOnly? EndDate
);
