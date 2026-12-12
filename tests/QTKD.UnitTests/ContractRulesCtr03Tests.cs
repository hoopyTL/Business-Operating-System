using System.Globalization;
using QTKD.Api.Domain.Enums;
using QTKD.Api.Domain.Rules;

namespace QTKD.UnitTests;

// Unit tests cho quy tắc CTR-03, luồng chuyển trạng thái hợp đồng và khoảng ngày hiệu lực
public sealed class ContractRulesCtr03Tests
{
    [Fact]
    public void ValidateStatusTransition_DraftToApproved_ReturnsCtr03Violation()
    {
        // Act: thử nhảy thẳng từ Draft sang Approved (vi phạm CTR-03)
        var violation = ContractRules.ValidateStatusTransition(
            ContractStatus.Draft,
            ContractStatus.Approved);

        // Assert
        Assert.NotNull(violation);
        Assert.Equal("status", violation.Field);
        Assert.Equal(ContractRules.Ctr03DirectApprovalForbiddenCode, violation.Code);
    }

    [Theory]
    [InlineData(ContractStatus.Draft, ContractStatus.PendingApproval)]
    [InlineData(ContractStatus.Draft, ContractStatus.Cancelled)]
    [InlineData(ContractStatus.RevisionRequested, ContractStatus.PendingApproval)]
    [InlineData(ContractStatus.RevisionRequested, ContractStatus.Cancelled)]
    [InlineData(ContractStatus.PendingApproval, ContractStatus.Approved)]
    [InlineData(ContractStatus.PendingApproval, ContractStatus.RevisionRequested)]
    [InlineData(ContractStatus.PendingApproval, ContractStatus.Rejected)]
    [InlineData(ContractStatus.Draft, ContractStatus.Draft)]
    public void ValidateStatusTransition_AllowedTransitions_ReturnsNull(
        ContractStatus currentStatus,
        ContractStatus targetStatus)
    {
        // Act
        var violation = ContractRules.ValidateStatusTransition(currentStatus, targetStatus);

        // Assert
        Assert.Null(violation);
    }

    [Theory]
    [InlineData(ContractStatus.Draft, ContractStatus.Rejected)]
    [InlineData(ContractStatus.RevisionRequested, ContractStatus.Approved)]
    [InlineData(ContractStatus.Approved, ContractStatus.Draft)]
    [InlineData(ContractStatus.Approved, ContractStatus.PendingApproval)]
    [InlineData(ContractStatus.Rejected, ContractStatus.PendingApproval)]
    [InlineData(ContractStatus.Cancelled, ContractStatus.PendingApproval)]
    public void ValidateStatusTransition_DisallowedTransitions_ReturnsInvalidTransitionViolation(
        ContractStatus currentStatus,
        ContractStatus targetStatus)
    {
        // Act
        var violation = ContractRules.ValidateStatusTransition(currentStatus, targetStatus);

        // Assert
        Assert.NotNull(violation);
        Assert.Equal("status", violation.Field);
        Assert.Equal(ContractRules.InvalidStatusTransitionCode, violation.Code);
    }

    [Theory]
    [InlineData(ContractStatus.Draft)]
    [InlineData(ContractStatus.RevisionRequested)]
    public void ValidateCanSubmitFromStatus_SubmittableStatuses_ReturnsTrueAndNoViolation(ContractStatus status)
    {
        // Act
        var canSubmit = ContractRules.CanSubmitFromStatus(status);
        var violation = ContractRules.ValidateCanSubmitFromStatus(status);

        // Assert
        Assert.True(canSubmit);
        Assert.Null(violation);
    }

    [Theory]
    [InlineData(ContractStatus.PendingApproval)]
    [InlineData(ContractStatus.Approved)]
    [InlineData(ContractStatus.Rejected)]
    [InlineData(ContractStatus.Cancelled)]
    public void ValidateCanSubmitFromStatus_NonSubmittableStatuses_ReturnsInvalidTransitionViolation(ContractStatus status)
    {
        // Act
        var canSubmit = ContractRules.CanSubmitFromStatus(status);
        var violation = ContractRules.ValidateCanSubmitFromStatus(status);

        // Assert
        Assert.False(canSubmit);
        Assert.NotNull(violation);
        Assert.Equal("status", violation.Field);
        Assert.Equal(ContractRules.InvalidStatusTransitionCode, violation.Code);
    }

    [Fact]
    public void ValidateEffectiveDateRange_StartBeforeEnd_ReturnsNull()
    {
        // Act
        var violation = ContractRules.ValidateEffectiveDateRange(
            new DateOnly(2026, 6, 1),
            new DateOnly(2027, 5, 31));

        // Assert
        Assert.Null(violation);
    }

    [Theory]
    [InlineData("2026-06-01", "2026-06-01")]
    [InlineData("2026-06-02", "2026-06-01")]
    public void ValidateEffectiveDateRange_EndNotAfterStart_ReturnsInvalidDateRangeViolation(
        string start,
        string end)
    {
        // Act
        var violation = ContractRules.ValidateEffectiveDateRange(
            DateOnly.Parse(start, CultureInfo.InvariantCulture),
            DateOnly.Parse(end, CultureInfo.InvariantCulture));

        // Assert
        Assert.NotNull(violation);
        Assert.Equal("endDate", violation.Field);
        Assert.Equal(ContractRules.InvalidEffectiveDateRangeCode, violation.Code);
    }
}
