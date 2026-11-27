using QTKD.Api.Domain.Enums;

namespace QTKD.Api.Domain.Entities;

public class Contract
{
    public int Id { get; set; }
    public string ContractNo { get; set; } = string.Empty;
    public int CustomerId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal TotalValue { get; set; }
    public string? PaymentTerms { get; set; }
    public string? ServiceTerms { get; set; }
    public ContractStatus Status { get; set; } = ContractStatus.Draft;
    public DateTime? SubmittedAt { get; set; }
    public string? SubmissionKey { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public Customer Customer { get; set; } = null!;
    public ICollection<ContractAttachment> Attachments { get; set; } = [];
    public ICollection<PriceList> PriceLists { get; set; } = [];
}
