using QTKD.Api.Domain.Entities;
using QTKD.Api.Domain.Enums;

namespace QTKD.UnitTests.Builders;

// Tạo dữ liệu Contract hợp lệ mặc định cho unit test, chỉ thay đổi đúng thuộc tính cần kiểm chứng
internal sealed class ContractTestBuilder
{
    private string _contractNo = "HD-2026-018";
    private Customer? _customer = new()
    {
        Id = 1,
        Code = "KH-2026-001",
        Name = "Cong ty Minh Phat",
        Status = CustomerStatus.Active
    };

    private DateOnly _startDate = new(2026, 6, 1);
    private DateOnly _endDate = new(2027, 5, 31);
    private decimal _totalValue = 850_000_000m;
    private string? _serviceTerms = "Dich vu van chuyen container tuyen Nam - Bac";
    private ContractStatus _status = ContractStatus.Draft;
    private List<ContractAttachment> _attachments =
    [
        new()
        {
            Id = 1,
            ContractId = 1,
            FileName = "HD-2026-018-draft.pdf",
            FileUrl = "/storage/contracts/HD-2026-018-draft.pdf"
        }
    ];

    public ContractTestBuilder WithContractNo(string contractNo)
    {
        _contractNo = contractNo;
        return this;
    }

    public ContractTestBuilder WithCustomer(Customer? customer)
    {
        _customer = customer;
        return this;
    }

    public ContractTestBuilder WithCustomerStatus(CustomerStatus status)
    {
        _customer = new Customer
        {
            Id = 1,
            Code = "KH-2026-001",
            Name = "Cong ty Minh Phat",
            Status = status
        };
        return this;
    }

    public ContractTestBuilder WithEffectiveDates(DateOnly startDate, DateOnly endDate)
    {
        _startDate = startDate;
        _endDate = endDate;
        return this;
    }

    public ContractTestBuilder WithTotalValue(decimal totalValue)
    {
        _totalValue = totalValue;
        return this;
    }

    public ContractTestBuilder WithServiceTerms(string? serviceTerms)
    {
        _serviceTerms = serviceTerms;
        return this;
    }

    public ContractTestBuilder WithStatus(ContractStatus status)
    {
        _status = status;
        return this;
    }

    public ContractTestBuilder WithoutAttachments()
    {
        _attachments = [];
        return this;
    }

    public ContractTestBuilder WithAttachments(params ContractAttachment[] attachments)
    {
        _attachments = [.. attachments];
        return this;
    }

    public Contract Build() =>
        new()
        {
            Id = 1,
            ContractNo = _contractNo,
            CustomerId = _customer?.Id ?? 0,
            Customer = _customer!,
            StartDate = _startDate,
            EndDate = _endDate,
            TotalValue = _totalValue,
            PaymentTerms = "Net 30",
            ServiceTerms = _serviceTerms,
            Status = _status,
            Attachments = _attachments
        };
}
