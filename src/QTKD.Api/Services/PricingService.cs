using Microsoft.EntityFrameworkCore;
using QTKD.Api.Common;
using QTKD.Api.Data;
using QTKD.Api.Domain.Entities;
using QTKD.Api.Domain.Enums;
using QTKD.Api.DTOs.Pricing;
using QTKD.Api.Exceptions;

namespace QTKD.Api.Services;

public class PricingService(QtkdDbContext dbContext) : IPricingService
{
    public async Task<IReadOnlyList<PriceListResponse>> GetAllPriceListsAsync(
        int? customerId = null,
        int? contractId = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.PriceLists.AsNoTracking();

        // Lọc bảng giá theo khách hàng hoặc hợp đồng nếu client truyền tham số
        if (customerId.HasValue)
        {
            query = query.Where(p => p.CustomerId == customerId.Value);
        }

        if (contractId.HasValue)
        {
            query = query.Where(p => p.ContractId == contractId.Value);
        }

        return await query
            .OrderBy(p => p.Id)
            .Select(p => new PriceListResponse(
                p.Id,
                p.Name,
                p.CustomerId,
                p.Customer != null ? p.Customer.Name : null,
                p.ContractId,
                p.Contract != null ? p.Contract.ContractNo : null,
                p.EffectiveDate,
                p.EndDate,
                p.Items.Count,
                p.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<PriceListDetailResponse> GetPriceListByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        // Tải chi tiết bảng giá kèm danh sách các hạng mục đơn giá trực thuộc
        var priceList = await dbContext.PriceLists
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new PriceListDetailResponse(
                p.Id,
                p.Name,
                p.CustomerId,
                p.Customer != null ? p.Customer.Name : null,
                p.ContractId,
                p.Contract != null ? p.Contract.ContractNo : null,
                p.EffectiveDate,
                p.EndDate,
                p.CreatedAt,
                p.Items
                    .OrderBy(i => i.Id)
                    .Select(i => new PriceItemResponse(
                        i.Id,
                        i.PriceListId,
                        i.ServiceCode,
                        i.ServiceName,
                        i.Unit,
                        i.UnitPrice))
                    .ToList()))
            .FirstOrDefaultAsync(cancellationToken);

        return priceList ?? throw new NotFoundException(
            "PRICE_LIST_NOT_FOUND",
            $"PriceList with id {id} was not found.");
    }

    public async Task<PriceListDetailResponse> CreatePriceListAsync(
        CreatePriceListRequest request,
        CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra tên bảng giá và các khóa tham chiếu đầu vào
        var name = request.Name?.Trim() ?? string.Empty;
        var errors = new List<ApiErrorDetail>();

        if (string.IsNullOrWhiteSpace(name))
        {
            errors.Add(new ApiErrorDetail("name", "PriceList name is required."));
        }
        else if (name.Length > 200)
        {
            errors.Add(new ApiErrorDetail("name", "PriceList name must not exceed 200 characters."));
        }

        if (request.CustomerId is <= 0)
        {
            errors.Add(new ApiErrorDetail("customerId", "CustomerId must be a positive integer when provided."));
        }

        if (request.ContractId is <= 0)
        {
            errors.Add(new ApiErrorDetail("contractId", "ContractId must be a positive integer when provided."));
        }

        if (request.EffectiveDate == default)
        {
            errors.Add(new ApiErrorDetail("effectiveDate", "EffectiveDate is required."));
        }

        if (errors.Count > 0)
        {
            throw new ValidationException("PriceList data is invalid.", errors);
        }

        // 2. Kiểm tra khoảng hiệu lực bảng giá nếu có EndDate
        if (request.EndDate.HasValue && request.EndDate.Value < request.EffectiveDate)
        {
            throw new BusinessRuleException(
                "INVALID_EFFECTIVE_DATE_RANGE",
                "EndDate must be on or after EffectiveDate.",
                [new ApiErrorDetail("endDate", "EndDate must be on or after EffectiveDate.")]);
        }

        // 3. Kiểm tra Customer tham chiếu tồn tại và đang Active (nếu có truyền)
        Customer? customer = null;
        if (request.CustomerId.HasValue)
        {
            customer = await dbContext.Customers
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.CustomerId.Value, cancellationToken)
                ?? throw new NotFoundException(
                    "CUSTOMER_NOT_FOUND",
                    $"Customer with id {request.CustomerId.Value} was not found.");

            if (customer.Status != CustomerStatus.Active)
            {
                throw new BusinessRuleException(
                    "CUSTOMER_NOT_ACTIVE",
                    $"Customer '{customer.Code}' is not Active and cannot be linked to a price list.",
                    [new ApiErrorDetail("customerId", "Referenced customer must be in Active status.")]);
            }
        }

        // 4. Kiểm tra Contract tham chiếu tồn tại và khớp với CustomerId (nếu cả hai cùng truyền)
        Contract? contract = null;
        if (request.ContractId.HasValue)
        {
            contract = await dbContext.Contracts
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.ContractId.Value, cancellationToken)
                ?? throw new NotFoundException(
                    "CONTRACT_NOT_FOUND",
                    $"Contract with id {request.ContractId.Value} was not found.");

            if (customer is not null && contract.CustomerId != customer.Id)
            {
                throw new BusinessRuleException(
                    "PRICE_LIST_CUSTOMER_CONTRACT_MISMATCH",
                    $"Contract '{contract.ContractNo}' does not belong to customer '{customer.Code}'.",
                    [new ApiErrorDetail("contractId", "Contract must belong to the specified CustomerId.")]);
            }
        }

        // 5. Lưu bảng giá mới vào PostgreSQL
        var priceList = new PriceList
        {
            Name = name,
            CustomerId = request.CustomerId,
            ContractId = request.ContractId,
            EffectiveDate = request.EffectiveDate,
            EndDate = request.EndDate,
            CreatedAt = DateTime.UtcNow
        };

        dbContext.PriceLists.Add(priceList);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new PriceListDetailResponse(
            priceList.Id,
            priceList.Name,
            priceList.CustomerId,
            customer?.Name,
            priceList.ContractId,
            contract?.ContractNo,
            priceList.EffectiveDate,
            priceList.EndDate,
            priceList.CreatedAt,
            []);
    }

    public async Task<IReadOnlyList<PriceItemResponse>> GetItemsAsync(
        int priceListId,
        CancellationToken cancellationToken = default)
    {
        // Đảm bảo bảng giá cha tồn tại trước khi đọc danh sách hạng mục
        var exists = await dbContext.PriceLists
            .AsNoTracking()
            .AnyAsync(p => p.Id == priceListId, cancellationToken);

        if (!exists)
        {
            throw new NotFoundException(
                "PRICE_LIST_NOT_FOUND",
                $"PriceList with id {priceListId} was not found.");
        }

        return await dbContext.PriceItems
            .AsNoTracking()
            .Where(i => i.PriceListId == priceListId)
            .OrderBy(i => i.Id)
            .Select(i => new PriceItemResponse(
                i.Id,
                i.PriceListId,
                i.ServiceCode,
                i.ServiceName,
                i.Unit,
                i.UnitPrice))
            .ToListAsync(cancellationToken);
    }

    public async Task<PriceItemResponse> AddItemAsync(
        int priceListId,
        CreatePriceItemRequest request,
        CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra liên kết PriceList cha phải tồn tại
        var priceListExists = await dbContext.PriceLists
            .AsNoTracking()
            .AnyAsync(p => p.Id == priceListId, cancellationToken);

        if (!priceListExists)
        {
            throw new NotFoundException(
                "PRICE_LIST_NOT_FOUND",
                $"PriceList with id {priceListId} was not found.");
        }

        // 2. Kiểm tra các trường mô tả dịch vụ bắt buộc và giới hạn độ dài
        var serviceCode = request.ServiceCode?.Trim() ?? string.Empty;
        var serviceName = request.ServiceName?.Trim() ?? string.Empty;
        var unit = request.Unit?.Trim() ?? string.Empty;

        var errors = new List<ApiErrorDetail>();
        if (string.IsNullOrWhiteSpace(serviceCode))
        {
            errors.Add(new ApiErrorDetail("serviceCode", "ServiceCode is required."));
        }
        else if (serviceCode.Length > 50)
        {
            errors.Add(new ApiErrorDetail("serviceCode", "ServiceCode must not exceed 50 characters."));
        }

        if (string.IsNullOrWhiteSpace(serviceName))
        {
            errors.Add(new ApiErrorDetail("serviceName", "ServiceName is required."));
        }
        else if (serviceName.Length > 200)
        {
            errors.Add(new ApiErrorDetail("serviceName", "ServiceName must not exceed 200 characters."));
        }

        if (string.IsNullOrWhiteSpace(unit))
        {
            errors.Add(new ApiErrorDetail("unit", "Unit is required."));
        }
        else if (unit.Length > 50)
        {
            errors.Add(new ApiErrorDetail("unit", "Unit must not exceed 50 characters."));
        }

        if (errors.Count > 0)
        {
            throw new ValidationException("PriceItem data is invalid.", errors);
        }

        // 3. Kiểm tra quy tắc đơn giá hợp lệ (UnitPrice > 0)
        if (request.UnitPrice <= 0)
        {
            throw new BusinessRuleException(
                "INVALID_UNIT_PRICE",
                "UnitPrice must be greater than 0.",
                [new ApiErrorDetail("unitPrice", "UnitPrice must be greater than 0.")]);
        }

        // 4. Kiểm tra không trùng mã dịch vụ trong cùng một bảng giá
        var codePattern = EscapeLikePattern(serviceCode);
        var duplicateCode = await dbContext.PriceItems
            .AsNoTracking()
            .AnyAsync(
                i => i.PriceListId == priceListId && EF.Functions.ILike(i.ServiceCode, codePattern, "\\"),
                cancellationToken);

        if (duplicateCode)
        {
            throw new ConflictException(
                "PRICE_ITEM_SERVICE_CODE_EXISTS",
                $"ServiceCode '{serviceCode}' already exists in price list {priceListId}.",
                [new ApiErrorDetail("serviceCode", $"ServiceCode '{serviceCode}' already exists in this price list.")]);
        }

        // 5. Lưu hạng mục đơn giá mới
        var item = new PriceItem
        {
            PriceListId = priceListId,
            ServiceCode = serviceCode,
            ServiceName = serviceName,
            Unit = unit,
            UnitPrice = request.UnitPrice
        };

        dbContext.PriceItems.Add(item);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new PriceItemResponse(
            item.Id,
            item.PriceListId,
            item.ServiceCode,
            item.ServiceName,
            item.Unit,
            item.UnitPrice);
    }

    private static string EscapeLikePattern(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
