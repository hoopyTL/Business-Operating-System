using Microsoft.EntityFrameworkCore;
using QTKD.Api.Common;
using QTKD.Api.Data;
using QTKD.Api.Domain.Entities;
using QTKD.Api.Domain.Enums;
using QTKD.Api.Domain.Rules;
using QTKD.Api.DTOs.Contracts;
using QTKD.Api.Exceptions;

namespace QTKD.Api.Services;

public class ContractService(QtkdDbContext dbContext) : IContractService
{
    public async Task<IReadOnlyList<ContractSummaryResponse>> GetAllAsync(
        int? customerId = null,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Contracts.AsNoTracking();

        // Lọc theo khách hàng nếu client truyền customerId
        if (customerId.HasValue)
        {
            query = query.Where(c => c.CustomerId == customerId.Value);
        }

        // Lọc theo trạng thái hợp đồng nếu client truyền status hợp lệ
        if (!string.IsNullOrWhiteSpace(status))
        {
            var parsedStatus = ParseContractStatus(status, "status");
            query = query.Where(c => c.Status == parsedStatus);
        }

        return await query
            .OrderBy(c => c.Id)
            .Select(c => new ContractSummaryResponse(
                c.Id,
                c.ContractNo,
                c.CustomerId,
                c.Customer.Code,
                c.Customer.Name,
                c.StartDate,
                c.EndDate,
                c.TotalValue,
                c.Status.ToString(),
                c.SubmittedAt,
                c.SubmissionKey,
                c.Attachments.Count,
                c.CreatedAt,
                c.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<ContractDetailResponse> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        // Truy vấn chi tiết hợp đồng kèm thông tin khách hàng và danh sách tệp đính kèm
        var contract = await dbContext.Contracts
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
                c.SubmissionKey,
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

        // Ném NotFoundException để GlobalExceptionMiddleware chuyển thành HTTP 404 chuẩn
        return contract ?? throw new NotFoundException(
            "CONTRACT_NOT_FOUND",
            $"Contract with id {id} was not found.");
    }

    public async Task<ContractDetailResponse> CreateAsync(
        CreateContractRequest request,
        CancellationToken cancellationToken = default)
    {
        // 1. Chuẩn hóa và kiểm tra trường đầu vào cơ bản + danh sách tệp đính kèm (nếu có)
        var contractNo = request.ContractNo?.Trim() ?? string.Empty;
        var paymentTerms = NormalizeOptional(request.PaymentTerms);
        var serviceTerms = NormalizeOptional(request.ServiceTerms);

        var errors = CollectContractFieldErrors(
            contractNo,
            request.CustomerId,
            request.StartDate,
            request.EndDate,
            request.TotalValue,
            paymentTerms,
            serviceTerms);

        var normalizedAttachments = new List<(string FileName, string FileUrl)>();
        if (request.Attachments is not null)
        {
            for (var i = 0; i < request.Attachments.Count; i++)
            {
                var item = request.Attachments[i];
                if (item is null)
                {
                    errors.Add(new ApiErrorDetail($"attachments[{i}]", "Attachment item must not be null."));
                    continue;
                }

                var fileName = item.FileName?.Trim() ?? string.Empty;
                var fileUrl = item.FileUrl?.Trim() ?? string.Empty;

                if (string.IsNullOrWhiteSpace(fileName))
                {
                    errors.Add(new ApiErrorDetail($"attachments[{i}].fileName", "Attachment FileName is required."));
                }
                else if (fileName.Length > 255)
                {
                    errors.Add(new ApiErrorDetail($"attachments[{i}].fileName", "Attachment FileName must not exceed 255 characters."));
                }

                if (string.IsNullOrWhiteSpace(fileUrl))
                {
                    errors.Add(new ApiErrorDetail($"attachments[{i}].fileUrl", "Attachment FileUrl is required."));
                }
                else if (fileUrl.Length > 1000)
                {
                    errors.Add(new ApiErrorDetail($"attachments[{i}].fileUrl", "Attachment FileUrl must not exceed 1000 characters."));
                }

                normalizedAttachments.Add((fileName, fileUrl));
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationException("Contract data is invalid.", errors);
        }

        // 2. Chặn ngay khoảng ngày hiệu lực không hợp lệ (EndDate <= StartDate)
        var dateViolation = ContractRules.ValidateEffectiveDateRange(request.StartDate, request.EndDate);
        if (dateViolation is not null)
        {
            throw new BusinessRuleException(
                dateViolation.Code,
                dateViolation.Message,
                [new ApiErrorDetail(dateViolation.Field, dateViolation.Message)]);
        }

        // 3. Kiểm tra khách hàng tham chiếu phải tồn tại và đang Active
        var customer = await EnsureActiveCustomerAsync(request.CustomerId, cancellationToken);

        // 4. Kiểm tra trùng số hợp đồng không phân biệt hoa thường
        var contractNoPattern = EscapeLikePattern(contractNo);
        var contractNoExists = await dbContext.Contracts
            .AsNoTracking()
            .AnyAsync(c => EF.Functions.ILike(c.ContractNo, contractNoPattern, "\\"), cancellationToken);

        if (contractNoExists)
        {
            throw new ConflictException(
                "CONTRACT_NO_ALREADY_EXISTS",
                $"Contract number '{contractNo}' already exists.",
                [new ApiErrorDetail("contractNo", $"Contract number '{contractNo}' is already in use.")]);
        }

        // 5. Khởi tạo hợp đồng luôn ở trạng thái Draft và lưu vào PostgreSQL
        var now = DateTime.UtcNow;
        var contract = new Contract
        {
            ContractNo = contractNo,
            CustomerId = customer.Id,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            TotalValue = request.TotalValue,
            PaymentTerms = paymentTerms,
            ServiceTerms = serviceTerms,
            Status = ContractStatus.Draft,
            CreatedAt = now,
            Attachments = normalizedAttachments
                .Select(a => new ContractAttachment
                {
                    FileName = a.FileName,
                    FileUrl = a.FileUrl,
                    UploadedAt = now
                })
                .ToList()
        };

        dbContext.Contracts.Add(contract);
        await dbContext.SaveChangesAsync(cancellationToken);

        contract.Customer = customer;
        return MapToDetailResponse(contract);
    }

    public async Task<ContractDetailResponse> UpdateAsync(
        int id,
        UpdateContractRequest request,
        CancellationToken cancellationToken = default)
    {
        // 1. Tải hợp đồng hiện có kèm khách hàng và danh sách tệp đính kèm
        var contract = await dbContext.Contracts
            .Include(c => c.Customer)
            .Include(c => c.Attachments)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException(
                "CONTRACT_NOT_FOUND",
                $"Contract with id {id} was not found.");

        // 2. Cưỡng chế CTR-01 trước tiên: chỉ cho sửa hợp đồng ở Draft hoặc RevisionRequested
        var editViolation = ContractRules.ValidateCanEdit(contract.Status);
        if (editViolation is not null)
        {
            throw new BusinessRuleException(
                editViolation.Code,
                editViolation.Message,
                [new ApiErrorDetail(editViolation.Field, editViolation.Message)]);
        }

        // 3. Kiểm tra nếu client cố đổi trạng thái qua PUT (cưỡng chế CTR-03 và chặn bỏ qua /submit)
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var requestedStatus = ParseContractStatus(request.Status, "status");
            if (requestedStatus != contract.Status)
            {
                var transitionViolation = ContractRules.ValidateStatusTransition(contract.Status, requestedStatus);
                if (transitionViolation is not null)
                {
                    throw new BusinessRuleException(
                        transitionViolation.Code,
                        transitionViolation.Message,
                        [new ApiErrorDetail(transitionViolation.Field, transitionViolation.Message)]);
                }

                throw new BusinessRuleException(
                    "CONTRACT_STATUS_CHANGE_NOT_ALLOWED_ON_UPDATE",
                    "Contract status cannot be changed directly via PUT. Use POST /api/contracts/{id}/submit to submit for approval.",
                    [new ApiErrorDetail("status", "Direct status updates via PUT are not allowed.")]);
            }
        }

        // 4. Chuẩn hóa và kiểm tra trường dữ liệu đầu vào
        var contractNo = request.ContractNo?.Trim() ?? string.Empty;
        var paymentTerms = NormalizeOptional(request.PaymentTerms);
        var serviceTerms = NormalizeOptional(request.ServiceTerms);

        var errors = CollectContractFieldErrors(
            contractNo,
            request.CustomerId,
            request.StartDate,
            request.EndDate,
            request.TotalValue,
            paymentTerms,
            serviceTerms);

        if (errors.Count > 0)
        {
            throw new ValidationException("Contract data is invalid.", errors);
        }

        // 5. Kiểm tra khoảng ngày hiệu lực StartDate < EndDate
        var dateViolation = ContractRules.ValidateEffectiveDateRange(request.StartDate, request.EndDate);
        if (dateViolation is not null)
        {
            throw new BusinessRuleException(
                dateViolation.Code,
                dateViolation.Message,
                [new ApiErrorDetail(dateViolation.Field, dateViolation.Message)]);
        }

        // 6. Kiểm tra khách hàng tham chiếu tồn tại và đang Active
        var customer = await EnsureActiveCustomerAsync(request.CustomerId, cancellationToken);

        // 7. Kiểm tra trùng số hợp đồng với bản ghi khác
        var contractNoPattern = EscapeLikePattern(contractNo);
        var duplicateContractNo = await dbContext.Contracts
            .AsNoTracking()
            .AnyAsync(
                c => c.Id != id && EF.Functions.ILike(c.ContractNo, contractNoPattern, "\\"),
                cancellationToken);

        if (duplicateContractNo)
        {
            throw new ConflictException(
                "CONTRACT_NO_ALREADY_EXISTS",
                $"Contract number '{contractNo}' already exists.",
                [new ApiErrorDetail("contractNo", $"Contract number '{contractNo}' is already in use.")]);
        }

        // 8. Áp dụng cập nhật (giữ nguyên danh sách tệp đính kèm hiện có) và lưu
        contract.ContractNo = contractNo;
        contract.CustomerId = customer.Id;
        contract.Customer = customer;
        contract.StartDate = request.StartDate;
        contract.EndDate = request.EndDate;
        contract.TotalValue = request.TotalValue;
        contract.PaymentTerms = paymentTerms;
        contract.ServiceTerms = serviceTerms;
        contract.UpdatedAt = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        return MapToDetailResponse(contract);
    }

    public async Task<ContractAttachmentResponse> AddAttachmentAsync(
        int contractId,
        AddContractAttachmentRequest request,
        CancellationToken cancellationToken = default)
    {
        // 1. Tìm hợp đồng cần bổ sung tệp đính kèm
        var contract = await dbContext.Contracts
            .FirstOrDefaultAsync(c => c.Id == contractId, cancellationToken)
            ?? throw new NotFoundException(
                "CONTRACT_NOT_FOUND",
                $"Contract with id {contractId} was not found.");

        // 2. Cưỡng chế CTR-01: chỉ cho thêm tệp khi hợp đồng ở Draft hoặc RevisionRequested
        var editViolation = ContractRules.ValidateCanEdit(contract.Status);
        if (editViolation is not null)
        {
            throw new BusinessRuleException(
                editViolation.Code,
                editViolation.Message,
                [new ApiErrorDetail(editViolation.Field, editViolation.Message)]);
        }

        // 3. Kiểm tra FileName và FileUrl bắt buộc + độ dài hợp lệ
        var fileName = request.FileName?.Trim() ?? string.Empty;
        var fileUrl = request.FileUrl?.Trim() ?? string.Empty;
        var errors = new List<ApiErrorDetail>();

        if (string.IsNullOrWhiteSpace(fileName))
        {
            errors.Add(new ApiErrorDetail("fileName", "Attachment FileName is required."));
        }
        else if (fileName.Length > 255)
        {
            errors.Add(new ApiErrorDetail("fileName", "Attachment FileName must not exceed 255 characters."));
        }

        if (string.IsNullOrWhiteSpace(fileUrl))
        {
            errors.Add(new ApiErrorDetail("fileUrl", "Attachment FileUrl is required."));
        }
        else if (fileUrl.Length > 1000)
        {
            errors.Add(new ApiErrorDetail("fileUrl", "Attachment FileUrl must not exceed 1000 characters."));
        }

        if (errors.Count > 0)
        {
            throw new ValidationException("Attachment data is invalid.", errors);
        }

        // 4. Lưu tệp đính kèm mới và cập nhật thời điểm chỉnh sửa hợp đồng
        var now = DateTime.UtcNow;
        var attachment = new ContractAttachment
        {
            ContractId = contract.Id,
            FileName = fileName,
            FileUrl = fileUrl,
            UploadedAt = now
        };

        dbContext.ContractAttachments.Add(attachment);
        contract.UpdatedAt = now;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ContractAttachmentResponse(
            attachment.Id,
            attachment.FileName,
            attachment.FileUrl,
            attachment.UploadedAt);
    }

    public async Task DeleteAttachmentAsync(
        int contractId,
        int attachmentId,
        CancellationToken cancellationToken = default)
    {
        // 1. Tìm hợp đồng kèm danh sách tệp đính kèm hiện tại
        var contract = await dbContext.Contracts
            .Include(c => c.Attachments)
            .FirstOrDefaultAsync(c => c.Id == contractId, cancellationToken)
            ?? throw new NotFoundException(
                "CONTRACT_NOT_FOUND",
                $"Contract with id {contractId} was not found.");

        // 2. Cưỡng chế CTR-01: không cho xóa tệp khi hợp đồng đã trình duyệt/khóa
        var editViolation = ContractRules.ValidateCanEdit(contract.Status);
        if (editViolation is not null)
        {
            throw new BusinessRuleException(
                editViolation.Code,
                editViolation.Message,
                [new ApiErrorDetail(editViolation.Field, editViolation.Message)]);
        }

        // 3. Tìm tệp theo attachmentId thuộc đúng hợp đồng và thực hiện xóa
        var attachment = contract.Attachments.FirstOrDefault(a => a.Id == attachmentId)
            ?? throw new NotFoundException(
                "CONTRACT_ATTACHMENT_NOT_FOUND",
                $"Attachment with id {attachmentId} was not found on contract {contractId}.");

        dbContext.ContractAttachments.Remove(attachment);
        contract.UpdatedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<SubmitContractResponse> SubmitAsync(
        int id,
        string? idempotencyKeyHeader = null,
        SubmitContractRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        const string approvalSimulationNote =
            "Approval workflow is simulated in the current phase: the contract is validated and transitioned to PendingApproval without creating multi-level approval tasks.";

        // 1. Chuẩn hóa và đối chiếu khóa chống gửi lặp từ header Idempotency-Key và body submissionKey
        var effectiveKey = ResolveSubmissionKey(idempotencyKeyHeader, request?.SubmissionKey);

        // 2. Tải hợp đồng kèm thông tin khách hàng và tệp đính kèm để kiểm tra CTR-02
        var contract = await dbContext.Contracts
            .Include(c => c.Customer)
            .Include(c => c.Attachments)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException(
                "CONTRACT_NOT_FOUND",
                $"Contract with id {id} was not found.");

        // 3. Chống submit lặp: nếu đã ở PendingApproval thì chỉ trả replay khi khớp đúng SubmissionKey
        if (contract.Status == ContractStatus.PendingApproval)
        {
            if (!string.IsNullOrEmpty(effectiveKey) &&
                string.Equals(contract.SubmissionKey, effectiveKey, StringComparison.Ordinal))
            {
                return new SubmitContractResponse(
                    contract.Id,
                    contract.ContractNo,
                    ContractStatus.PendingApproval.ToString(),
                    ContractStatus.PendingApproval.ToString(),
                    contract.SubmittedAt ?? contract.UpdatedAt ?? contract.CreatedAt,
                    contract.SubmissionKey,
                    true,
                    approvalSimulationNote);
            }

            throw new ConflictException(
                "CONTRACT_ALREADY_SUBMITTED",
                $"Contract '{contract.ContractNo}' has already been submitted for approval.",
                [new ApiErrorDetail("status", "Contract is already in PendingApproval status.")]);
        }

        // 4. Kiểm tra trạng thái nguồn hợp lệ (chỉ cho gửi từ Draft hoặc RevisionRequested)
        var sourceStatusViolation = ContractRules.ValidateCanSubmitFromStatus(contract.Status);
        if (sourceStatusViolation is not null)
        {
            throw new ConflictException(
                sourceStatusViolation.Code,
                sourceStatusViolation.Message,
                [new ApiErrorDetail(sourceStatusViolation.Field, sourceStatusViolation.Message)]);
        }

        // 5. Kiểm tra luồng chuyển trạng thái sang PendingApproval theo CTR-03 (không nhảy thẳng Approved)
        var transitionViolation = ContractRules.ValidateStatusTransition(contract.Status, ContractStatus.PendingApproval);
        if (transitionViolation is not null)
        {
            throw new BusinessRuleException(
                transitionViolation.Code,
                transitionViolation.Message,
                [new ApiErrorDetail(transitionViolation.Field, transitionViolation.Message)]);
        }

        // 6. Cưỡng chế CTR-02: gom đầy đủ mọi điều kiện còn thiếu; nếu thiếu thì từ chối và giữ nguyên DB
        var ctr02Violations = ContractRules.ValidateForSubmit(contract);
        if (ctr02Violations.Count > 0)
        {
            var details = ctr02Violations
                .Select(v => new ApiErrorDetail(v.Field, v.Message))
                .ToList();

            throw new BusinessRuleException(
                ContractRules.Ctr02SubmitRequirementsNotMetCode,
                "Contract does not satisfy submission requirements (CTR-02).",
                details);
        }

        // 7. Kiểm tra khóa SubmissionKey không bị dùng trùng cho hợp đồng khác
        if (!string.IsNullOrEmpty(effectiveKey))
        {
            var keyUsedByAnother = await dbContext.Contracts
                .AsNoTracking()
                .AnyAsync(c => c.Id != id && c.SubmissionKey == effectiveKey, cancellationToken);

            if (keyUsedByAnother)
            {
                throw new ConflictException(
                    "SUBMISSION_KEY_ALREADY_USED",
                    $"Submission key '{effectiveKey}' is already used by another contract.",
                    [new ApiErrorDetail("submissionKey", "Submission key must be unique across contracts.")]);
            }
        }

        // 8. Chuyển trạng thái sang PendingApproval, ghi nhận SubmittedAt/SubmissionKey và lưu PostgreSQL
        var previousStatus = contract.Status.ToString();
        var now = DateTime.UtcNow;

        contract.Status = ContractStatus.PendingApproval;
        contract.SubmittedAt = now;
        contract.SubmissionKey = effectiveKey;
        contract.UpdatedAt = now;

        await dbContext.SaveChangesAsync(cancellationToken);

        return new SubmitContractResponse(
            contract.Id,
            contract.ContractNo,
            previousStatus,
            contract.Status.ToString(),
            now,
            contract.SubmissionKey,
            false,
            approvalSimulationNote);
    }

    private static string? ResolveSubmissionKey(string? headerKey, string? bodyKey)
    {
        var normalizedHeader = NormalizeOptional(headerKey);
        var normalizedBody = NormalizeOptional(bodyKey);

        if (!string.IsNullOrEmpty(normalizedHeader) &&
            !string.IsNullOrEmpty(normalizedBody) &&
            !string.Equals(normalizedHeader, normalizedBody, StringComparison.Ordinal))
        {
            throw new ValidationException(
                "Submission key mismatch.",
                [new ApiErrorDetail(
                    "submissionKey",
                    "Idempotency-Key header and submissionKey body field must match when both are provided.")]);
        }

        var effectiveKey = normalizedHeader ?? normalizedBody;
        if (effectiveKey is { Length: > 100 })
        {
            throw new ValidationException(
                "Invalid submission key.",
                [new ApiErrorDetail("submissionKey", "SubmissionKey must not exceed 100 characters.")]);
        }

        return effectiveKey;
    }

    private async Task<Customer> EnsureActiveCustomerAsync(int customerId, CancellationToken cancellationToken)
    {
        var customer = await dbContext.Customers
            .FirstOrDefaultAsync(c => c.Id == customerId, cancellationToken)
            ?? throw new NotFoundException(
                "CUSTOMER_NOT_FOUND",
                $"Customer with id {customerId} was not found.");

        if (customer.Status != CustomerStatus.Active)
        {
            throw new BusinessRuleException(
                "CUSTOMER_NOT_ACTIVE",
                $"Customer '{customer.Code}' is not Active and cannot be referenced by a contract.",
                [new ApiErrorDetail("customerId", "Referenced customer must be in Active status.")]);
        }

        return customer;
    }

    private static List<ApiErrorDetail> CollectContractFieldErrors(
        string contractNo,
        int customerId,
        DateOnly startDate,
        DateOnly endDate,
        decimal totalValue,
        string? paymentTerms,
        string? serviceTerms)
    {
        var errors = new List<ApiErrorDetail>();

        if (string.IsNullOrWhiteSpace(contractNo))
        {
            errors.Add(new ApiErrorDetail("contractNo", "ContractNo is required."));
        }
        else if (contractNo.Length > 50)
        {
            errors.Add(new ApiErrorDetail("contractNo", "ContractNo must not exceed 50 characters."));
        }

        if (customerId <= 0)
        {
            errors.Add(new ApiErrorDetail("customerId", "CustomerId must be a positive integer."));
        }

        if (startDate == default)
        {
            errors.Add(new ApiErrorDetail("startDate", "StartDate is required."));
        }

        if (endDate == default)
        {
            errors.Add(new ApiErrorDetail("endDate", "EndDate is required."));
        }

        if (totalValue < 0)
        {
            errors.Add(new ApiErrorDetail("totalValue", "TotalValue must be greater than or equal to 0."));
        }

        if (paymentTerms is { Length: > 1000 })
        {
            errors.Add(new ApiErrorDetail("paymentTerms", "PaymentTerms must not exceed 1000 characters."));
        }

        if (serviceTerms is { Length: > 2000 })
        {
            errors.Add(new ApiErrorDetail("serviceTerms", "ServiceTerms must not exceed 2000 characters."));
        }

        return errors;
    }

    private static ContractStatus ParseContractStatus(string value, string fieldName)
    {
        var trimmed = value.Trim();
        if (!int.TryParse(trimmed, out _) &&
            Enum.TryParse<ContractStatus>(trimmed, ignoreCase: true, out var parsed) &&
            Enum.IsDefined(parsed))
        {
            return parsed;
        }

        throw new ValidationException(
            "Invalid contract status value.",
            [new ApiErrorDetail(
                fieldName,
                "Status must be one of: Draft, PendingApproval, RevisionRequested, Approved, Rejected, Cancelled.")]);
    }

    private static string EscapeLikePattern(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ContractDetailResponse MapToDetailResponse(Contract contract) =>
        new(
            contract.Id,
            contract.ContractNo,
            contract.CustomerId,
            contract.Customer.Code,
            contract.Customer.Name,
            contract.StartDate,
            contract.EndDate,
            contract.TotalValue,
            contract.PaymentTerms,
            contract.ServiceTerms,
            contract.Status.ToString(),
            contract.SubmittedAt,
            contract.SubmissionKey,
            contract.CreatedAt,
            contract.UpdatedAt,
            contract.Attachments
                .OrderBy(a => a.Id)
                .Select(a => new ContractAttachmentResponse(
                    a.Id,
                    a.FileName,
                    a.FileUrl,
                    a.UploadedAt))
                .ToList());
}
