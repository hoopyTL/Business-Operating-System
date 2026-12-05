using QTKD.Api.Domain.Entities;
using QTKD.Api.Domain.Enums;

namespace QTKD.Api.Domain.Rules;

// Tập trung toàn bộ quy tắc nghiệp vụ hợp đồng (CTR-01, CTR-02, CTR-03) ở tầng Domain thuần C#
public static class ContractRules
{
    public const string Ctr01NotEditableCode = "CTR_01_CONTRACT_NOT_EDITABLE";
    public const string Ctr02SubmitRequirementsNotMetCode = "CTR_02_SUBMIT_REQUIREMENTS_NOT_MET";
    public const string Ctr03DirectApprovalForbiddenCode = "CTR_03_DIRECT_APPROVAL_FORBIDDEN";
    public const string InvalidStatusTransitionCode = "INVALID_CONTRACT_STATUS_TRANSITION";
    public const string InvalidEffectiveDateRangeCode = "INVALID_EFFECTIVE_DATE_RANGE";

    // CTR-01: Chỉ cho phép chỉnh sửa hợp đồng hoặc tệp đính kèm khi đang ở Draft hoặc RevisionRequested
    public static bool CanEdit(ContractStatus status) =>
        status is ContractStatus.Draft or ContractStatus.RevisionRequested;

    public static RuleViolation? ValidateCanEdit(ContractStatus status) =>
        CanEdit(status)
            ? null
            : new RuleViolation(
                "status",
                Ctr01NotEditableCode,
                $"Contract in status '{status}' cannot be modified (CTR-01). Only Draft or RevisionRequested contracts are editable.");

    // Xác định trạng thái hợp lệ được phép gửi trình duyệt (US03)
    public static bool CanSubmitFromStatus(ContractStatus status) =>
        status is ContractStatus.Draft or ContractStatus.RevisionRequested;

    public static RuleViolation? ValidateCanSubmitFromStatus(ContractStatus status) =>
        CanSubmitFromStatus(status)
            ? null
            : new RuleViolation(
                "status",
                InvalidStatusTransitionCode,
                $"Contract in status '{status}' cannot be submitted for approval. Only Draft or RevisionRequested contracts can be submitted.");

    // Kiểm tra khoảng ngày hiệu lực StartDate < EndDate
    public static RuleViolation? ValidateEffectiveDateRange(DateOnly startDate, DateOnly endDate) =>
        startDate < endDate
            ? null
            : new RuleViolation(
                "endDate",
                InvalidEffectiveDateRangeCode,
                "EndDate must be strictly later than StartDate.");

    // CTR-02: Gom đầy đủ toàn bộ điều kiện còn thiếu trước khi gửi hợp đồng trình duyệt
    public static IReadOnlyList<RuleViolation> ValidateForSubmit(Contract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);

        var violations = new List<RuleViolation>();

        // 1. Khách hàng phải tồn tại và đang ở trạng thái Active
        if (contract.Customer is null || contract.Customer.Status != CustomerStatus.Active)
        {
            violations.Add(new RuleViolation(
                "customerId",
                "CTR_02_CUSTOMER_NOT_ACTIVE",
                "Referenced customer must exist and be in Active status before submission (CTR-02)."));
        }

        // 2. Ngày hiệu lực hợp đồng phải hợp lệ (StartDate < EndDate)
        if (contract.StartDate >= contract.EndDate)
        {
            violations.Add(new RuleViolation(
                "endDate",
                "CTR_02_INVALID_EFFECTIVE_DATE",
                "EndDate must be strictly later than StartDate before submission (CTR-02)."));
        }

        // 3. Giá trị hợp đồng phải lớn hơn 0 (giả định demo cho CTR-02)
        if (contract.TotalValue <= 0)
        {
            violations.Add(new RuleViolation(
                "totalValue",
                "CTR_02_INVALID_TOTAL_VALUE",
                "TotalValue must be greater than 0 before submission (CTR-02)."));
        }

        // 4. Điều khoản dịch vụ không được để trống (giả định demo cho CTR-02)
        if (string.IsNullOrWhiteSpace(contract.ServiceTerms))
        {
            violations.Add(new RuleViolation(
                "serviceTerms",
                "CTR_02_MISSING_SERVICE_TERMS",
                "ServiceTerms is required before submission (CTR-02)."));
        }

        // 5. Phải có ít nhất 1 tệp đính kèm hợp lệ có tên và đường dẫn (giả định demo cho CTR-02)
        var hasValidAttachment = contract.Attachments.Any(attachment =>
            !string.IsNullOrWhiteSpace(attachment.FileName) &&
            !string.IsNullOrWhiteSpace(attachment.FileUrl));

        if (!hasValidAttachment)
        {
            violations.Add(new RuleViolation(
                "attachments",
                "CTR_02_MISSING_ATTACHMENTS",
                "At least one valid contract attachment is required before submission (CTR-02)."));
        }

        return violations;
    }

    // CTR-03: Kiểm tra chuyển trạng thái hợp lệ và chặn tuyệt đối Draft -> Approved
    public static RuleViolation? ValidateStatusTransition(ContractStatus currentStatus, ContractStatus targetStatus)
    {
        if (currentStatus == targetStatus)
        {
            return null;
        }

        if (currentStatus == ContractStatus.Draft && targetStatus == ContractStatus.Approved)
        {
            return new RuleViolation(
                "status",
                Ctr03DirectApprovalForbiddenCode,
                "Cannot transition contract directly from Draft to Approved (CTR-03). Submit the contract to PendingApproval first.");
        }

        var isAllowed = (currentStatus, targetStatus) switch
        {
            (ContractStatus.Draft, ContractStatus.PendingApproval) => true,
            (ContractStatus.Draft, ContractStatus.Cancelled) => true,
            (ContractStatus.RevisionRequested, ContractStatus.PendingApproval) => true,
            (ContractStatus.RevisionRequested, ContractStatus.Cancelled) => true,
            (ContractStatus.PendingApproval, ContractStatus.Approved) => true,
            (ContractStatus.PendingApproval, ContractStatus.RevisionRequested) => true,
            (ContractStatus.PendingApproval, ContractStatus.Rejected) => true,
            _ => false
        };

        return isAllowed
            ? null
            : new RuleViolation(
                "status",
                InvalidStatusTransitionCode,
                $"Transition from '{currentStatus}' to '{targetStatus}' is not allowed.");
    }
}
