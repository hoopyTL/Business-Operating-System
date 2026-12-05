namespace QTKD.Api.DTOs.Customers;

// Dữ liệu đầu vào khi cập nhật thông tin và trạng thái khách hàng
public sealed record UpdateCustomerRequest(
    string Code,
    string Name,
    string? TaxCode,
    string? Address,
    string? Representative,
    string? ContactInfo,
    string? Status
);
