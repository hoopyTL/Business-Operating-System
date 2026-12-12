using QTKD.Api.Domain.Enums;
using QTKD.Api.Domain.Rules;

namespace QTKD.UnitTests;

// Unit tests cho quy tắc CTR-01: chỉ cho sửa hợp đồng ở Draft hoặc RevisionRequested
public sealed class ContractRulesCtr01Tests
{
    [Theory]
    [InlineData(ContractStatus.Draft)]
    [InlineData(ContractStatus.RevisionRequested)]
    public void CanEdit_EditableStatuses_ReturnsTrueAndNoViolation(ContractStatus status)
    {
        // Act: kiểm tra quyền sửa với các trạng thái được phép chỉnh sửa
        var canEdit = ContractRules.CanEdit(status);
        var violation = ContractRules.ValidateCanEdit(status);

        // Assert: hợp lệ và không phát sinh lỗi CTR-01
        Assert.True(canEdit);
        Assert.Null(violation);
    }

    [Theory]
    [InlineData(ContractStatus.PendingApproval)]
    [InlineData(ContractStatus.Approved)]
    [InlineData(ContractStatus.Rejected)]
    [InlineData(ContractStatus.Cancelled)]
    public void ValidateCanEdit_NonEditableStatuses_ReturnsCtr01Violation(ContractStatus status)
    {
        // Act: kiểm tra quyền sửa với các trạng thái đã khóa/chờ duyệt
        var canEdit = ContractRules.CanEdit(status);
        var violation = ContractRules.ValidateCanEdit(status);

        // Assert: từ chối đúng mã lỗi CTR-01 trên trường status
        Assert.False(canEdit);
        Assert.NotNull(violation);
        Assert.Equal("status", violation.Field);
        Assert.Equal(ContractRules.Ctr01NotEditableCode, violation.Code);
    }
}
