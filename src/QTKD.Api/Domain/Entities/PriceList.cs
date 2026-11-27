namespace QTKD.Api.Domain.Entities;

public class PriceList
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? CustomerId { get; set; }
    public int? ContractId { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Customer? Customer { get; set; }
    public Contract? Contract { get; set; }
    public ICollection<PriceItem> Items { get; set; } = [];
}
