using Microsoft.EntityFrameworkCore;
using QTKD.Api.Data;
using QTKD.Api.DTOs.Contracts;

namespace QTKD.Api.Services;

public class ContractService(QtkdDbContext dbContext) : IContractService
{
    public async Task<ContractDetailResponse?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await dbContext.Contracts
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new ContractDetailResponse(
                c.Id,
                c.ContractNo,
                c.CustomerId,
                c.Customer.Code,
                c.Customer.Name,
                c.StartDate,
                c.EndDate,
                c.TotalValue,
                c.PaymentTerms,
                c.ServiceTerms,
                c.Status.ToString(),
                c.SubmittedAt,
                c.CreatedAt,
                c.UpdatedAt,
                c.Attachments
                    .OrderBy(a => a.Id)
                    .Select(a => new ContractAttachmentResponse(
                        a.Id,
                        a.FileName,
                        a.FileUrl,
                        a.UploadedAt))
                    .ToList()))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
