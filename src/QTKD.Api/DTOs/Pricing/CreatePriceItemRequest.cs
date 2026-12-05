namespace QTKD.Api.DTOs.Pricing;

// Dữ liệu đầu vào khi thêm hạng mục dịch vụ vào bảng giá
public sealed record CreatePriceItemRequest(
    string ServiceCode,
    string ServiceName,
    string Unit,
    decimal UnitPrice
);
