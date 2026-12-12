using System.Globalization;
using QTKD.Api.Domain.Entities;
using QTKD.Api.Domain.Enums;
using QTKD.Api.Domain.Rules;
using QTKD.UnitTests.Builders;

namespace QTKD.UnitTests;

// Unit tests cho quy tắc CTR-02: kiểm tra đầy đủ 5 điều kiện bắt buộc trước khi trình duyệt hợp đồng
public sealed class ContractRulesCtr02Tests
{
    [Theory]
    [InlineData(ContractStatus.Draft)]
    [InlineData(ContractStatus.RevisionRequested)]
    public void ValidateForSubmit_AllRequirementsSatisfied_ReturnsEmptyViolations(ContractStatus status)
    {
        // Arrange: hợp đồng đủ 5 điều kiện CTR-02
        var contract = new ContractTestBuilder()
            .WithStatus(status)
            .Build();

        // Act
        var violations = ContractRules.ValidateForSubmit(contract);

        // Assert
        Assert.Empty(violations);
    }

    [Fact]
    public void ValidateForSubmit_NullContract_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => ContractRules.ValidateForSubmit(null!));
    }

    [Fact]
    public void ValidateForSubmit_MissingCustomer_ReturnsCustomerNotActiveViolation()
    {
        // Arrange
        var contract = new ContractTestBuilder()
            .WithCustomer(null)
            .Build();

        // Act
        var violations = ContractRules.ValidateForSubmit(contract);

        // Assert
        var violation = Assert.Single(violations);
        Assert.Equal("customerId", violation.Field);
        Assert.Equal("CTR_02_CUSTOMER_NOT_ACTIVE", violation.Code);
    }

    [Fact]
    public void ValidateForSubmit_SuspendedCustomer_ReturnsCustomerNotActiveViolation()
    {
        // Arrange
        var contract = new ContractTestBuilder()
            .WithCustomerStatus(CustomerStatus.Suspended)
            .Build();

        // Act
        var violations = ContractRules.ValidateForSubmit(contract);

        // Assert
        var violation = Assert.Single(violations);
        Assert.Equal("customerId", violation.Field);
        Assert.Equal("CTR_02_CUSTOMER_NOT_ACTIVE", violation.Code);
    }

    [Theory]
    [InlineData("2026-06-01", "2026-06-01")]
    [InlineData("2026-06-02", "2026-06-01")]
    public void ValidateForSubmit_InvalidEffectiveDateRange_ReturnsDateViolation(string start, string end)
    {
        // Arrange
        var contract = new ContractTestBuilder()
            .WithEffectiveDates(
                DateOnly.Parse(start, CultureInfo.InvariantCulture),
                DateOnly.Parse(end, CultureInfo.InvariantCulture))
            .Build();

        // Act
        var violations = ContractRules.ValidateForSubmit(contract);

        // Assert
        var violation = Assert.Single(violations);
        Assert.Equal("endDate", violation.Field);
        Assert.Equal("CTR_02_INVALID_EFFECTIVE_DATE", violation.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1000)]
    public void ValidateForSubmit_NonPositiveTotalValue_ReturnsTotalValueViolation(decimal totalValue)
    {
        // Arrange
        var contract = new ContractTestBuilder()
            .WithTotalValue(totalValue)
            .Build();

        // Act
        var violations = ContractRules.ValidateForSubmit(contract);

        // Assert
        var violation = Assert.Single(violations);
        Assert.Equal("totalValue", violation.Field);
        Assert.Equal("CTR_02_INVALID_TOTAL_VALUE", violation.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateForSubmit_MissingServiceTerms_ReturnsServiceTermsViolation(string? serviceTerms)
    {
        // Arrange
        var contract = new ContractTestBuilder()
            .WithServiceTerms(serviceTerms)
            .Build();

        // Act
        var violations = ContractRules.ValidateForSubmit(contract);

        // Assert
        var violation = Assert.Single(violations);
        Assert.Equal("serviceTerms", violation.Field);
        Assert.Equal("CTR_02_MISSING_SERVICE_TERMS", violation.Code);
    }

    [Fact]
    public void ValidateForSubmit_NoAttachments_ReturnsAttachmentsViolation()
    {
        // Arrange
        var contract = new ContractTestBuilder()
            .WithoutAttachments()
            .Build();

        // Act
        var violations = ContractRules.ValidateForSubmit(contract);

        // Assert
        var violation = Assert.Single(violations);
        Assert.Equal("attachments", violation.Field);
        Assert.Equal("CTR_02_MISSING_ATTACHMENTS", violation.Code);
    }

    [Theory]
    [InlineData("", "/storage/contracts/draft.pdf")]
    [InlineData("   ", "/storage/contracts/draft.pdf")]
    [InlineData("draft.pdf", "")]
    [InlineData("draft.pdf", "   ")]
    public void ValidateForSubmit_IncompleteAttachmentMetadata_ReturnsAttachmentsViolation(
        string fileName,
        string fileUrl)
    {
        // Arrange: có phần tử attachment nhưng thiếu FileName hoặc FileUrl hợp lệ
        var contract = new ContractTestBuilder()
            .WithAttachments(new ContractAttachment
            {
                Id = 1,
                ContractId = 1,
                FileName = fileName,
                FileUrl = fileUrl
            })
            .Build();

        // Act
        var violations = ContractRules.ValidateForSubmit(contract);

        // Assert
        var violation = Assert.Single(violations);
        Assert.Equal("attachments", violation.Field);
        Assert.Equal("CTR_02_MISSING_ATTACHMENTS", violation.Code);
    }

    [Fact]
    public void ValidateForSubmit_MultipleMissingConditions_AggregatesAllViolations()
    {
        // Arrange: hợp đồng thiếu đồng thời Customer Active, TotalValue, ServiceTerms và Attachments
        var contract = new ContractTestBuilder()
            .WithCustomerStatus(CustomerStatus.Suspended)
            .WithTotalValue(0)
            .WithServiceTerms(" ")
            .WithoutAttachments()
            .Build();

        // Act
        var violations = ContractRules.ValidateForSubmit(contract);

        // Assert: gom đầy đủ toàn bộ 4 lỗi thay vì dừng ở lỗi đầu tiên
        var codes = violations.Select(v => v.Code).ToList();
        Assert.Equal(4, codes.Count);
        Assert.Contains("CTR_02_CUSTOMER_NOT_ACTIVE", codes);
        Assert.Contains("CTR_02_INVALID_TOTAL_VALUE", codes);
        Assert.Contains("CTR_02_MISSING_SERVICE_TERMS", codes);
        Assert.Contains("CTR_02_MISSING_ATTACHMENTS", codes);
    }
}
