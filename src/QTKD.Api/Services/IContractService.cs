using QTKD.Api.DTOs.Contracts;

namespace QTKD.Api.Services;

public interface IContractService
{
    Task<ContractDetailResponse?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
}
