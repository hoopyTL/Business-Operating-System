using QTKD.Api.DTOs.Pricing;

namespace QTKD.Api.Services;

public interface IPricingService
{
    Task<IReadOnlyList<PriceListResponse>> GetAllPriceListsAsync(
        int? customerId = null,
        int? contractId = null,
        CancellationToken cancellationToken = default);

    Task<PriceListDetailResponse> GetPriceListByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<PriceListDetailResponse> CreatePriceListAsync(
        CreatePriceListRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PriceItemResponse>> GetItemsAsync(
        int priceListId,
        CancellationToken cancellationToken = default);

    Task<PriceItemResponse> AddItemAsync(
        int priceListId,
        CreatePriceItemRequest request,
        CancellationToken cancellationToken = default);
}
