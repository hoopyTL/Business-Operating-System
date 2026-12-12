using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using QTKD.Api.Domain.Enums;
using QTKD.Api.Domain.Rules;
using QTKD.Api.DTOs.Contracts;
using QTKD.IntegrationTests.Infrastructure;

namespace QTKD.IntegrationTests;

// Integration tests cho phân hệ Contract (TC03, TC04, TC07 và kiểm chứng các lỗi đã vá)
public sealed class ContractsIntegrationTests(QtkdWebApplicationFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    [Trait("TestCase", "TC03")]
    public async Task TC03_UpdateContract_InDraft_UpdatesDatabaseAndPreservesAttachments()
    {
        // Arrange: tạo khách hàng và hợp đồng ở trạng thái Draft kèm 1 tệp đính kèm
        var customer = await CreateActiveCustomerAsync("KH-2026-001", "Cong ty Minh Phat");
        var draft = await CreateDraftContractAsync(
            customer.Id,
            "HD-2026-018",
            totalValue: 500_000_000m,
            serviceTerms: "Dieu khoan ban dau",
            includeAttachment: true);

        var updateRequest = new UpdateContractRequest(
            "HD-2026-018",
            customer.Id,
            new DateOnly(2026, 7, 1),
            new DateOnly(2027, 6, 30),
            920_000_000m,
            "Net 45",
            "Dieu khoan dich vu container da cap nhat");

        // Act
        var response = await Client.PutAsJsonAsync($"/api/contracts/{draft.Id}", updateRequest);

        // Assert 1 & 2: HTTP 200 OK + response cập nhật đúng
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadSuccessAsync<ContractDetailResponse>(response);
        Assert.Equal(920_000_000m, body.Data!.TotalValue);
        Assert.Equal("Net 45", body.Data.PaymentTerms);
        Assert.Equal("Dieu khoan dich vu container da cap nhat", body.Data.ServiceTerms);
        Assert.Equal(ContractStatus.Draft.ToString(), body.Data.Status);
        Assert.Single(body.Data.Attachments);

        // Assert 3: đọc trực tiếp từ PostgreSQL xác nhận thay đổi và tệp đính kèm vẫn còn nguyên
        var dbContract = await Factory.QueryDbAsync(db =>
            db.Contracts
                .AsNoTracking()
                .Include(c => c.Attachments)
                .FirstAsync(c => c.Id == draft.Id));

        Assert.Equal(ContractStatus.Draft, dbContract.Status);
        Assert.Equal(new DateOnly(2026, 7, 1), dbContract.StartDate);
        Assert.Equal(new DateOnly(2027, 6, 30), dbContract.EndDate);
        Assert.Equal(920_000_000m, dbContract.TotalValue);
        Assert.Equal("Net 45", dbContract.PaymentTerms);
        Assert.Equal("Dieu khoan dich vu container da cap nhat", dbContract.ServiceTerms);
        Assert.NotNull(dbContract.UpdatedAt);
        Assert.Single(dbContract.Attachments);
    }

    [Fact]
    [Trait("TestCase", "TC04")]
    public async Task TC04_UpdateContract_InPendingApproval_RejectedByCtr01AndDatabaseUnchanged()
    {
        // Arrange: tạo hợp đồng hợp lệ và submit sang PendingApproval
        var customer = await CreateActiveCustomerAsync("KH-2026-001", "Cong ty Minh Phat");
        var contract = await CreateDraftContractAsync(customer.Id, "HD-2026-018");

        var submitResponse = await Client.PostAsync($"/api/contracts/{contract.Id}/submit", null);
        Assert.Equal(HttpStatusCode.OK, submitResponse.StatusCode);

        var beforeSnapshot = await Factory.QueryDbAsync(db =>
            db.Contracts.AsNoTracking().FirstAsync(c => c.Id == contract.Id));
        Assert.Equal(ContractStatus.PendingApproval, beforeSnapshot.Status);

        // Act: thử sửa hợp đồng đang ở PendingApproval
        var editAttempt = new UpdateContractRequest(
            contract.ContractNo,
            customer.Id,
            contract.StartDate,
            contract.EndDate,
            999_999_999m,
            "Net 7",
            "Thu sua hop dong sau khi trinh duyet");

        var editResponse = await Client.PutAsJsonAsync($"/api/contracts/{contract.Id}", editAttempt);

        // Assert 1 & 2: bị chặn bởi CTR-01 (HTTP 422)
        Assert.Equal(HttpStatusCode.UnprocessableEntity, editResponse.StatusCode);
        var errorBody = await ReadErrorAsync(editResponse);
        Assert.Equal(ContractRules.Ctr01NotEditableCode, errorBody.Error!.Code);

        // Act phụ: thử thêm tệp đính kèm khi đang ở PendingApproval cũng phải bị chặn bởi CTR-01
        var addAttachmentResponse = await Client.PostAsJsonAsync(
            $"/api/contracts/{contract.Id}/attachments",
            new AddContractAttachmentRequest("extra.pdf", "/storage/contracts/extra.pdf"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, addAttachmentResponse.StatusCode);
        var attachmentError = await ReadErrorAsync(addAttachmentResponse);
        Assert.Equal(ContractRules.Ctr01NotEditableCode, attachmentError.Error!.Code);

        // Assert 3: đọc lại DB xác nhận toàn bộ trường dữ liệu và UpdatedAt giữ nguyên 100%
        var afterSnapshot = await Factory.QueryDbAsync(db =>
            db.Contracts
                .AsNoTracking()
                .Include(c => c.Attachments)
                .FirstAsync(c => c.Id == contract.Id));

        Assert.Equal(ContractStatus.PendingApproval, afterSnapshot.Status);
        Assert.Equal(beforeSnapshot.TotalValue, afterSnapshot.TotalValue);
        Assert.Equal(beforeSnapshot.PaymentTerms, afterSnapshot.PaymentTerms);
        Assert.Equal(beforeSnapshot.ServiceTerms, afterSnapshot.ServiceTerms);
        Assert.Equal(beforeSnapshot.UpdatedAt, afterSnapshot.UpdatedAt);
        Assert.Single(afterSnapshot.Attachments);
    }

    [Fact]
    [Trait("TestCase", "TC04")]
    public async Task TC04_UpdateContract_InPendingApprovalWithStatusField_ReturnsCtr01InsteadOfGenericStatusError()
    {
        // Arrange: kiểm chứng bản vá Lỗi 1 — sửa hợp đồng PendingApproval kèm trường status="Approved"
        var customer = await CreateActiveCustomerAsync("KH-2026-004", "Cong ty Logistics A");
        var contract = await CreateDraftContractAsync(customer.Id, "HD-2026-024");

        var submitResponse = await Client.PostAsync($"/api/contracts/{contract.Id}/submit", null);
        Assert.Equal(HttpStatusCode.OK, submitResponse.StatusCode);

        var editWithStatus = new UpdateContractRequest(
            contract.ContractNo,
            customer.Id,
            contract.StartDate,
            contract.EndDate,
            contract.TotalValue,
            contract.PaymentTerms,
            contract.ServiceTerms,
            ContractStatus.Approved.ToString());

        // Act
        var response = await Client.PutAsJsonAsync($"/api/contracts/{contract.Id}", editWithStatus);

        // Assert: phải trả đúng mã lỗi CTR-01 (không trả thông báo gây hiểu nhầm bảo dùng /submit)
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errorBody = await ReadErrorAsync(response);
        Assert.Equal(ContractRules.Ctr01NotEditableCode, errorBody.Error!.Code);

        var dbContract = await Factory.QueryDbAsync(db =>
            db.Contracts.AsNoTracking().FirstAsync(c => c.Id == contract.Id));
        Assert.Equal(ContractStatus.PendingApproval, dbContract.Status);
    }

    [Fact]
    [Trait("TestCase", "TC07")]
    public async Task TC07_UpdateContract_DirectDraftToApproved_RejectedByCtr03AndRemainsDraft()
    {
        // Arrange: hợp đồng ở trạng thái Draft
        var customer = await CreateActiveCustomerAsync("KH-2026-001", "Cong ty Minh Phat");
        var draft = await CreateDraftContractAsync(
            customer.Id,
            "HD-2026-018",
            totalValue: 600_000_000m,
            serviceTerms: "Dieu khoan goc");

        // Act: thử chuyển thẳng Draft -> Approved qua PUT /api/contracts/{id}
        var bypassRequest = new UpdateContractRequest(
            draft.ContractNo,
            customer.Id,
            draft.StartDate,
            draft.EndDate,
            700_000_000m,
            draft.PaymentTerms,
            "Co tinh sua va duyet tat",
            ContractStatus.Approved.ToString());

        var response = await Client.PutAsJsonAsync($"/api/contracts/{draft.Id}", bypassRequest);

        // Assert 1 & 2: HTTP 422 + đúng mã lỗi CTR-03
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errorBody = await ReadErrorAsync(response);
        Assert.Equal(ContractRules.Ctr03DirectApprovalForbiddenCode, errorBody.Error!.Code);

        // Assert 3: DB vẫn giữ nguyên trạng thái Draft và không bị ghi đè dữ liệu
        var dbContract = await Factory.QueryDbAsync(db =>
            db.Contracts.AsNoTracking().FirstAsync(c => c.Id == draft.Id));

        Assert.Equal(ContractStatus.Draft, dbContract.Status);
        Assert.Equal(600_000_000m, dbContract.TotalValue);
        Assert.Equal("Dieu khoan goc", dbContract.ServiceTerms);
    }

    [Fact]
    public async Task CreateContract_MissingStartDate_Returns400ValidationErrorAndDoesNotPersist()
    {
        // Arrange: kiểm chứng bản vá Lỗi 2a — bỏ trống startDate trong JSON (mặc định DateOnly = 0001-01-01)
        var customer = await CreateActiveCustomerAsync("KH-2026-005", "Cong ty Van Tai B");
        var payload = $$"""
            {
              "contractNo": "HD-2026-025",
              "customerId": {{customer.Id}},
              "endDate": "2027-05-31",
              "totalValue": 500000000
            }
            """;

        using var content = new StringContent(payload, Encoding.UTF8, "application/json");

        // Act
        var response = await Client.PostAsync("/api/contracts", content);

        // Assert: trả 400 VALIDATION_ERROR thay vì tạo hợp đồng với StartDate = 0001-01-01
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errorBody = await ReadErrorAsync(response);
        Assert.Equal("VALIDATION_ERROR", errorBody.Error!.Code);
        Assert.Contains(errorBody.Error.Details, d => d.Field.Equals("startDate", StringComparison.OrdinalIgnoreCase));

        var count = await Factory.QueryDbAsync(db => db.Contracts.CountAsync());
        Assert.Equal(0, count);
    }

    [Fact]
    public async Task CreateContract_NullElementInAttachmentsArray_Returns400InsteadOf500()
    {
        // Arrange: kiểm chứng bản vá Lỗi 2b — phần tử null trong mảng attachments không được gây HTTP 500
        var customer = await CreateActiveCustomerAsync("KH-2026-006", "Cong ty Van Tai C");
        var payload = $$"""
            {
              "contractNo": "HD-2026-026",
              "customerId": {{customer.Id}},
              "startDate": "2026-06-01",
              "endDate": "2027-05-31",
              "totalValue": 500000000,
              "attachments": [null]
            }
            """;

        using var content = new StringContent(payload, Encoding.UTF8, "application/json");

        // Act
        var response = await Client.PostAsync("/api/contracts", content);

        // Assert: trả 400 VALIDATION_ERROR sạch, không phát sinh NullReferenceException 500
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errorBody = await ReadErrorAsync(response);
        Assert.Equal("VALIDATION_ERROR", errorBody.Error!.Code);
        Assert.Contains(errorBody.Error.Details, d => d.Field.StartsWith("attachments[0]", StringComparison.OrdinalIgnoreCase));

        var count = await Factory.QueryDbAsync(db => db.Contracts.CountAsync());
        Assert.Equal(0, count);
    }
}
