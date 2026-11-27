namespace QTKD.Api.Domain.Entities;

public class ContractAttachment
{
    public int Id { get; set; }
    public int ContractId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string FileUrl { get; set; } = string.Empty;
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public Contract Contract { get; set; } = null!;
}
