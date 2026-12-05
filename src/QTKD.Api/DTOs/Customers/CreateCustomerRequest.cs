namespace QTKD.Api.DTOs.Customers;

// Dữ liệu đầu vào khi tạo mới khách hàng
public sealed record CreateCustomerRequest(
    string Code,
    string Name,
    string? TaxCode,
    string? Address,
    string? Representative,
    string? ContactInfo
);
