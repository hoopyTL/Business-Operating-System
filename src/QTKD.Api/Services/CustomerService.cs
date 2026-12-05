using Microsoft.EntityFrameworkCore;
using QTKD.Api.Common;
using QTKD.Api.Data;
using QTKD.Api.Domain.Entities;
using QTKD.Api.Domain.Enums;
using QTKD.Api.DTOs.Customers;
using QTKD.Api.Exceptions;

namespace QTKD.Api.Services;

public class CustomerService(QtkdDbContext dbContext) : ICustomerService
{
    public async Task<IReadOnlyList<CustomerResponse>> GetAllAsync(
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Customers.AsNoTracking();

        // Lọc theo trạng thái khách hàng nếu client truyền tham số status
        if (!string.IsNullOrWhiteSpace(status))
        {
            var parsedStatus = ParseCustomerStatus(status, "status");
            query = query.Where(c => c.Status == parsedStatus);
        }

        return await query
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

    public async Task<CustomerResponse> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        // Tìm khách hàng theo Id; ném NotFoundException nếu không tồn tại
        var customer = await dbContext.Customers
            .AsNoTracking()
            .Where(c => c.Id == id)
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
            .FirstOrDefaultAsync(cancellationToken);

        return customer ?? throw new NotFoundException(
            "CUSTOMER_NOT_FOUND",
            $"Customer with id {id} was not found.");
    }

    public async Task<CustomerResponse> CreateAsync(
        CreateCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        // 1. Chuẩn hóa và kiểm tra các trường bắt buộc + giới hạn độ dài
        var code = request.Code?.Trim() ?? string.Empty;
        var name = request.Name?.Trim() ?? string.Empty;
        var taxCode = NormalizeOptional(request.TaxCode);
        var address = NormalizeOptional(request.Address);
        var representative = NormalizeOptional(request.Representative);
        var contactInfo = NormalizeOptional(request.ContactInfo);

        ValidateCustomerFields(code, name, taxCode, address, representative, contactInfo);

        // 2. Kiểm tra trùng mã khách hàng không phân biệt hoa thường
        var codePattern = EscapeLikePattern(code);
        var codeExists = await dbContext.Customers
            .AsNoTracking()
            .AnyAsync(c => EF.Functions.ILike(c.Code, codePattern, "\\"), cancellationToken);

        if (codeExists)
        {
            throw new ConflictException(
                "CUSTOMER_CODE_ALREADY_EXISTS",
                $"Customer code '{code}' already exists.",
                [new ApiErrorDetail("code", $"Customer code '{code}' is already in use.")]);
        }

        // 3. Khởi tạo khách hàng mới ở trạng thái Active và lưu vào PostgreSQL
        var customer = new Customer
        {
            Code = code,
            Name = name,
            TaxCode = taxCode,
            Address = address,
            Representative = representative,
            ContactInfo = contactInfo,
            Status = CustomerStatus.Active,
            CreatedAt = DateTime.UtcNow
        };

        dbContext.Customers.Add(customer);
        await dbContext.SaveChangesAsync(cancellationToken);

        return MapToResponse(customer);
    }

    public async Task<CustomerResponse> UpdateAsync(
        int id,
        UpdateCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        // 1. Tìm khách hàng cần cập nhật
        var customer = await dbContext.Customers
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException(
                "CUSTOMER_NOT_FOUND",
                $"Customer with id {id} was not found.");

        // 2. Chuẩn hóa và kiểm tra dữ liệu đầu vào + trạng thái (nếu có truyền)
        var code = request.Code?.Trim() ?? string.Empty;
        var name = request.Name?.Trim() ?? string.Empty;
        var taxCode = NormalizeOptional(request.TaxCode);
        var address = NormalizeOptional(request.Address);
        var representative = NormalizeOptional(request.Representative);
        var contactInfo = NormalizeOptional(request.ContactInfo);

        var errors = CollectCustomerFieldErrors(code, name, taxCode, address, representative, contactInfo);

        CustomerStatus? nextStatus = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (TryParseCustomerStatus(request.Status, out var parsed))
            {
                nextStatus = parsed;
            }
            else
            {
                errors.Add(new ApiErrorDetail(
                    "status",
                    "Status must be one of: Active, Suspended."));
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationException("Customer data is invalid.", errors);
        }

        // 3. Kiểm tra trùng mã khách hàng với bản ghi khác
        var codePattern = EscapeLikePattern(code);
        var duplicateCode = await dbContext.Customers
            .AsNoTracking()
            .AnyAsync(c => c.Id != id && EF.Functions.ILike(c.Code, codePattern, "\\"), cancellationToken);

        if (duplicateCode)
        {
            throw new ConflictException(
                "CUSTOMER_CODE_ALREADY_EXISTS",
                $"Customer code '{code}' already exists.",
                [new ApiErrorDetail("code", $"Customer code '{code}' is already in use.")]);
        }

        // 4. Cập nhật các trường và ghi nhận thời điểm sửa đổi
        customer.Code = code;
        customer.Name = name;
        customer.TaxCode = taxCode;
        customer.Address = address;
        customer.Representative = representative;
        customer.ContactInfo = contactInfo;

        if (nextStatus.HasValue)
        {
            customer.Status = nextStatus.Value;
        }

        customer.UpdatedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return MapToResponse(customer);
    }

    private static void ValidateCustomerFields(
        string code,
        string name,
        string? taxCode,
        string? address,
        string? representative,
        string? contactInfo)
    {
        var errors = CollectCustomerFieldErrors(code, name, taxCode, address, representative, contactInfo);
        if (errors.Count > 0)
        {
            throw new ValidationException("Customer data is invalid.", errors);
        }
    }

    private static List<ApiErrorDetail> CollectCustomerFieldErrors(
        string code,
        string name,
        string? taxCode,
        string? address,
        string? representative,
        string? contactInfo)
    {
        var errors = new List<ApiErrorDetail>();

        if (string.IsNullOrWhiteSpace(code))
        {
            errors.Add(new ApiErrorDetail("code", "Customer code is required."));
        }
        else if (code.Length > 50)
        {
            errors.Add(new ApiErrorDetail("code", "Customer code must not exceed 50 characters."));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            errors.Add(new ApiErrorDetail("name", "Customer name is required."));
        }
        else if (name.Length > 200)
        {
            errors.Add(new ApiErrorDetail("name", "Customer name must not exceed 200 characters."));
        }

        if (taxCode is { Length: > 50 })
        {
            errors.Add(new ApiErrorDetail("taxCode", "TaxCode must not exceed 50 characters."));
        }

        if (address is { Length: > 500 })
        {
            errors.Add(new ApiErrorDetail("address", "Address must not exceed 500 characters."));
        }

        if (representative is { Length: > 150 })
        {
            errors.Add(new ApiErrorDetail("representative", "Representative must not exceed 150 characters."));
        }

        if (contactInfo is { Length: > 200 })
        {
            errors.Add(new ApiErrorDetail("contactInfo", "ContactInfo must not exceed 200 characters."));
        }

        return errors;
    }

    private static CustomerStatus ParseCustomerStatus(string value, string fieldName)
    {
        if (TryParseCustomerStatus(value, out var parsed))
        {
            return parsed;
        }

        throw new ValidationException(
            "Invalid customer status filter.",
            [new ApiErrorDetail(fieldName, "Status must be one of: Active, Suspended.")]);
    }

    private static bool TryParseCustomerStatus(string value, out CustomerStatus status)
    {
        var trimmed = value.Trim();
        if (int.TryParse(trimmed, out _))
        {
            status = default;
            return false;
        }

        return Enum.TryParse(trimmed, ignoreCase: true, out status) && Enum.IsDefined(status);
    }

    private static string EscapeLikePattern(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static CustomerResponse MapToResponse(Customer customer) =>
        new(
            customer.Id,
            customer.Code,
            customer.Name,
            customer.TaxCode,
            customer.Address,
            customer.Representative,
            customer.ContactInfo,
            customer.Status.ToString(),
            customer.CreatedAt,
            customer.UpdatedAt);
}
