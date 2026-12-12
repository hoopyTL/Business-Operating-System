using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Api.Domain.Enums;
using QTKD.Api.Domain.Rules;
using QTKD.Api.DTOs.Contracts;
using QTKD.Api.DTOs.Customers;
using QTKD.IntegrationTests.Infrastructure;

namespace QTKD.IntegrationTests;

// Integration tests cho luồng US03 — Gửi hợp đồng trình duyệt (TC05, TC06, TC08)
public sealed class ContractSubmissionIntegrationTests(QtkdWebApplicationFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    [Trait("TestCase", "TC05")]
    public async Task TC05_SubmitContract_MissingCtr02Requirements_RejectedAndRemainsDraftInDatabase()
    {
        // Arrange: tạo hợp đồng Draft còn thiếu TotalValue (> 0), ServiceTerms và Attachment
        var customer = await CreateActiveCustomerAsync("KH-2026-001", "Cong ty Minh Phat");
        var incompleteDraft = await CreateDraftContractAsync(
            customer.Id,
            "HD-2026-019",
            totalValue: 0m,
            serviceTerms: null,
            includeAttachment: false);

        // Act: gọi POST /api/contracts/{id}/submit khi thiếu điều kiện CTR-02
        var response = await Client.PostAsync($"/api/contracts/{incompleteDraft.Id}/submit", null);

        // Assert 1 & 2: HTTP 422 + gom đủ toàn bộ điều kiện thiếu
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errorBody = await ReadErrorAsync(response);
        Assert.Equal(ContractRules.Ctr02SubmitRequirementsNotMetCode, errorBody.Error!.Code);
        Assert.Contains(errorBody.Error.Details, d => d.Field == "totalValue");
        Assert.Contains(errorBody.Error.Details, d => d.Field == "serviceTerms");
        Assert.Contains(errorBody.Error.Details, d => d.Field == "attachments");

        // Assert 3: đọc trực tiếp DB xác nhận trạng thái vẫn là Draft, chưa ghi SubmittedAt/SubmissionKey
        var dbContract = await Factory.QueryDbAsync(db =>
            db.Contracts.AsNoTracking().FirstAsync(c => c.Id == incompleteDraft.Id));

        Assert.Equal(ContractStatus.Draft, dbContract.Status);
        Assert.Null(dbContract.SubmittedAt);
        Assert.Null(dbContract.SubmissionKey);
    }

    [Fact]
    [Trait("TestCase", "TC05")]
    public async Task TC05_SubmitContract_CustomerBecameSuspended_RejectedByCtr02AndRemainsDraft()
    {
        // Arrange: tạo hợp đồng đủ dữ liệu, sau đó chuyển Customer sang Suspended trước lúc submit
        var customer = await CreateActiveCustomerAsync("KH-2026-002", "Cong ty Bien Dong");
        var contract = await CreateDraftContractAsync(customer.Id, "HD-2026-020");

        var suspendResponse = await Client.PutAsJsonAsync(
            $"/api/customers/{customer.Id}",
            new UpdateCustomerRequest(
                customer.Code,
                customer.Name,
                customer.TaxCode,
                customer.Address,
                customer.Representative,
                customer.ContactInfo,
                CustomerStatus.Suspended.ToString()));
        Assert.Equal(HttpStatusCode.OK, suspendResponse.StatusCode);

        // Act
        var submitResponse = await Client.PostAsync($"/api/contracts/{contract.Id}/submit", null);

        // Assert: bị từ chối bởi CTR-02 (customerId) và DB giữ nguyên Draft
        Assert.Equal(HttpStatusCode.UnprocessableEntity, submitResponse.StatusCode);
        var errorBody = await ReadErrorAsync(submitResponse);
        Assert.Equal(ContractRules.Ctr02SubmitRequirementsNotMetCode, errorBody.Error!.Code);
        Assert.Contains(errorBody.Error.Details, d => d.Field == "customerId");

        var dbContract = await Factory.QueryDbAsync(db =>
            db.Contracts.AsNoTracking().FirstAsync(c => c.Id == contract.Id));
        Assert.Equal(ContractStatus.Draft, dbContract.Status);
        Assert.Null(dbContract.SubmittedAt);
    }

    [Fact]
    [Trait("TestCase", "TC06")]
    public async Task TC06_SubmitContract_ValidContract_TransitionsToPendingApprovalAndPersists()
    {
        // Arrange: mô phỏng đủ luồng ví dụ xuyên suốt (tạo Draft thiếu -> bổ sung -> submit thành công)
        var customer = await CreateActiveCustomerAsync("KH-2026-001", "Cong ty Minh Phat");
        var draft = await CreateDraftContractAsync(
            customer.Id,
            "HD-2026-018",
            totalValue: 0m,
            serviceTerms: null,
            includeAttachment: false);

        // Bổ sung TotalValue + ServiceTerms và Attachment hợp lệ
        var updateResponse = await Client.PutAsJsonAsync(
            $"/api/contracts/{draft.Id}",
            new UpdateContractRequest(
                draft.ContractNo,
                customer.Id,
                draft.StartDate,
                draft.EndDate,
                850_000_000m,
                "Net 30",
                "Dich vu van chuyen container tuyen Nam - Bac"));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var attachmentResponse = await Client.PostAsJsonAsync(
            $"/api/contracts/{draft.Id}/attachments",
            new AddContractAttachmentRequest("HD-2026-018-draft.pdf", "/storage/contracts/HD-2026-018-draft.pdf"));
        Assert.Equal(HttpStatusCode.Created, attachmentResponse.StatusCode);

        // Act: gửi trình duyệt kèm Idempotency-Key
        using var submitRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/contracts/{draft.Id}/submit");
        submitRequest.Headers.Add("Idempotency-Key", "sub-hd-2026-018-v1");
        var submitResponse = await Client.SendAsync(submitRequest);

        // Assert 1 & 2: HTTP 200 OK, chuyển từ Draft sang PendingApproval (không phải Approved)
        Assert.Equal(HttpStatusCode.OK, submitResponse.StatusCode);
        var body = await ReadSuccessAsync<SubmitContractResponse>(submitResponse);
        Assert.Equal(draft.Id, body.Data!.ContractId);
        Assert.Equal(ContractStatus.Draft.ToString(), body.Data.PreviousStatus);
        Assert.Equal(ContractStatus.PendingApproval.ToString(), body.Data.CurrentStatus);
        Assert.Equal("sub-hd-2026-018-v1", body.Data.SubmissionKey);
        Assert.False(body.Data.IsIdempotentReplay);

        // Assert 3: đọc lại qua GET /api/contracts/{id} và kiểm tra trực tiếp PostgreSQL
        var detailResponse = await Client.GetAsync($"/api/contracts/{draft.Id}");
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        var detailBody = await ReadSuccessAsync<ContractDetailResponse>(detailResponse);
        Assert.Equal(ContractStatus.PendingApproval.ToString(), detailBody.Data!.Status);
        Assert.NotNull(detailBody.Data.SubmittedAt);

        var dbContract = await Factory.QueryDbAsync(db =>
            db.Contracts.AsNoTracking().FirstAsync(c => c.Id == draft.Id));
        Assert.Equal(ContractStatus.PendingApproval, dbContract.Status);
        Assert.NotNull(dbContract.SubmittedAt);
        Assert.Equal("sub-hd-2026-018-v1", dbContract.SubmissionKey);
    }

    [Fact]
    [Trait("TestCase", "TC08")]
    public async Task TC08_SubmitContract_DuplicateSubmission_PreventsDuplicateProcessing()
    {
        // Arrange: submit hợp đồng lần đầu thành công với Idempotency-Key
        var customer = await CreateActiveCustomerAsync("KH-2026-001", "Cong ty Minh Phat");
        var contract = await CreateDraftContractAsync(customer.Id, "HD-2026-018");
        const string submissionKey = "sub-hd-2026-018-once";

        using var firstRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/contracts/{contract.Id}/submit");
        firstRequest.Headers.Add("Idempotency-Key", submissionKey);
        var firstResponse = await Client.SendAsync(firstRequest);
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

        var snapshotAfterFirst = await Factory.QueryDbAsync(db =>
            db.Contracts.AsNoTracking().FirstAsync(c => c.Id == contract.Id));
        Assert.NotNull(snapshotAfterFirst.SubmittedAt);

        // Act 1: gửi lặp cùng Idempotency-Key -> phải trả 200 idempotent replay, không ghi đè DB
        using var replayRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/contracts/{contract.Id}/submit");
        replayRequest.Headers.Add("Idempotency-Key", submissionKey);
        var replayResponse = await Client.SendAsync(replayRequest);

        Assert.Equal(HttpStatusCode.OK, replayResponse.StatusCode);
        var replayBody = await ReadSuccessAsync<SubmitContractResponse>(replayResponse);
        Assert.True(replayBody.Data!.IsIdempotentReplay);
        Assert.Equal(ContractStatus.PendingApproval.ToString(), replayBody.Data.CurrentStatus);

        // Act 2: gửi lặp không có key -> phải từ chối 409 CONTRACT_ALREADY_SUBMITTED
        var noKeyDuplicateResponse = await Client.PostAsync($"/api/contracts/{contract.Id}/submit", null);
        Assert.Equal(HttpStatusCode.Conflict, noKeyDuplicateResponse.StatusCode);
        var noKeyError = await ReadErrorAsync(noKeyDuplicateResponse);
        Assert.Equal("CONTRACT_ALREADY_SUBMITTED", noKeyError.Error!.Code);

        // Act 3: gửi lặp với key khác -> phải từ chối 409 CONTRACT_ALREADY_SUBMITTED
        using var differentKeyRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/contracts/{contract.Id}/submit");
        differentKeyRequest.Headers.Add("Idempotency-Key", "sub-hd-2026-018-different");
        var differentKeyResponse = await Client.SendAsync(differentKeyRequest);
        Assert.Equal(HttpStatusCode.Conflict, differentKeyResponse.StatusCode);
        var differentKeyError = await ReadErrorAsync(differentKeyResponse);
        Assert.Equal("CONTRACT_ALREADY_SUBMITTED", differentKeyError.Error!.Code);

        // Assert: đối chiếu trực tiếp PostgreSQL xác nhận SubmittedAt, SubmissionKey và UpdatedAt không hề thay đổi
        var snapshotAfterDuplicates = await Factory.QueryDbAsync(db =>
            db.Contracts.AsNoTracking().FirstAsync(c => c.Id == contract.Id));

        Assert.Equal(ContractStatus.PendingApproval, snapshotAfterDuplicates.Status);
        Assert.Equal(snapshotAfterFirst.SubmittedAt, snapshotAfterDuplicates.SubmittedAt);
        Assert.Equal(snapshotAfterFirst.SubmissionKey, snapshotAfterDuplicates.SubmissionKey);
        Assert.Equal(snapshotAfterFirst.UpdatedAt, snapshotAfterDuplicates.UpdatedAt);
    }

    [Fact]
    [Trait("TestCase", "TC08")]
    public async Task TC08_SubmitContract_ReuseSubmissionKeyOnDifferentContract_Returns409AndKeepsSecondDraft()
    {
        // Arrange: hợp đồng 1 đã dùng khóa sub-shared-key
        var customer = await CreateActiveCustomerAsync("KH-2026-001", "Cong ty Minh Phat");
        var firstContract = await CreateDraftContractAsync(customer.Id, "HD-2026-031");
        var secondContract = await CreateDraftContractAsync(customer.Id, "HD-2026-032");
        const string sharedKey = "sub-shared-key-001";

        using var firstRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/contracts/{firstContract.Id}/submit");
        firstRequest.Headers.Add("Idempotency-Key", sharedKey);
        var firstResponse = await Client.SendAsync(firstRequest);
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

        // Act: gửi hợp đồng 2 với cùng khóa của hợp đồng 1
        using var secondRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/contracts/{secondContract.Id}/submit");
        secondRequest.Headers.Add("Idempotency-Key", sharedKey);
        var secondResponse = await Client.SendAsync(secondRequest);

        // Assert: bị chặn 409 SUBMISSION_KEY_ALREADY_USED và hợp đồng 2 vẫn giữ nguyên Draft trong DB
        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);
        var errorBody = await ReadErrorAsync(secondResponse);
        Assert.Equal("SUBMISSION_KEY_ALREADY_USED", errorBody.Error!.Code);

        var dbSecond = await Factory.QueryDbAsync(db =>
            db.Contracts.AsNoTracking().FirstAsync(c => c.Id == secondContract.Id));
        Assert.Equal(ContractStatus.Draft, dbSecond.Status);
        Assert.Null(dbSecond.SubmittedAt);
        Assert.Null(dbSecond.SubmissionKey);
    }
}
