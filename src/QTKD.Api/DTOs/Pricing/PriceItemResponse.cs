namespace QTKD.Api.DTOs.Pricing;

// Thông tin một hạng mục dịch vụ và đơn giá thuộc bảng giá
public sealed record PriceItemResponse(
    int Id,
    int PriceListId,
    string ServiceCode,
    string ServiceName,
    string Unit,
    decimal UnitPrice
);
