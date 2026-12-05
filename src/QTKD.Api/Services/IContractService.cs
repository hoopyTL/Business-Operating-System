using QTKD.Api.DTOs.Contracts;

namespace QTKD.Api.Services;

public interface IContractService
{
    Task<IReadOnlyList<ContractSummaryResponse>> GetAllAsync(
        int? customerId = null,
        string? status = null,
        CancellationToken cancellationToken = default);

    Task<ContractDetailResponse> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<ContractDetailResponse> CreateAsync(
        CreateContractRequest request,
        CancellationToken cancellationToken = default);

    Task<ContractDetailResponse> UpdateAsync(
        int id,
        UpdateContractRequest request,
        CancellationToken cancellationToken = default);

    Task<ContractAttachmentResponse> AddAttachmentAsync(
        int contractId,
        AddContractAttachmentRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteAttachmentAsync(
        int contractId,
        int attachmentId,
        CancellationToken cancellationToken = default);

    Task<SubmitContractResponse> SubmitAsync(
        int id,
        string? idempotencyKeyHeader = null,
        SubmitContractRequest? request = null,
        CancellationToken cancellationToken = default);
}
