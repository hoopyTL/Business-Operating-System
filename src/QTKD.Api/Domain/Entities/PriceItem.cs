namespace QTKD.Api.Domain.Entities;

public class PriceItem
{
    public int Id { get; set; }
    public int PriceListId { get; set; }
    public string ServiceCode { get; set; } = string.Empty;
    public string ServiceName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }

    public PriceList PriceList { get; set; } = null!;
}
