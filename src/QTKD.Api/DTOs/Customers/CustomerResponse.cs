namespace QTKD.Api.DTOs.Customers;

public record CustomerResponse(
    int Id,
    string Code,
    string Name,
    string? TaxCode,
    string? Address,
    string? Representative,
    string? ContactInfo,
    string Status,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);
