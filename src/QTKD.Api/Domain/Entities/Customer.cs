using QTKD.Api.Domain.Enums;

namespace QTKD.Api.Domain.Entities;

public class Customer
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? TaxCode { get; set; }
    public string? Address { get; set; }
    public string? Representative { get; set; }
    public string? ContactInfo { get; set; }
    public CustomerStatus Status { get; set; } = CustomerStatus.Active;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<Contract> Contracts { get; set; } = [];
    public ICollection<PriceList> PriceLists { get; set; } = [];
}
