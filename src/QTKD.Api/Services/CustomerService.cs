using Microsoft.EntityFrameworkCore;
using QTKD.Api.Data;
using QTKD.Api.DTOs.Customers;

namespace QTKD.Api.Services;

public class CustomerService(QtkdDbContext dbContext) : ICustomerService
{
    public async Task<IReadOnlyList<CustomerResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.Customers
            .AsNoTracking()
            .OrderBy(c => c.Id)
            .Select(c => new CustomerResponse(
                c.Id,
                c.Code,
                c.Name,
                c.TaxCode,
                c.Address,
                c.Representative,
                c.ContactInfo,
                c.Status.ToString(),
                c.CreatedAt,
                c.UpdatedAt))
            .ToListAsync(cancellationToken);
    }
}
