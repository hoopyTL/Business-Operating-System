using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using QTKD.Api.DTOs.Contracts;
using QTKD.Api.DTOs.Customers;

namespace QTKD.IntegrationTests.Infrastructure;

// Lớp nền dùng chung cho các integration tests: reset qtkd_test trước mỗi test và hỗ trợ đọc JSON chuẩn
[Collection(PostgresIntegrationFixtureDefinition.Name)]
public abstract class IntegrationTestBase(QtkdWebApplicationFactory factory) : IAsyncLifetime
{
    protected static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected QtkdWebApplicationFactory Factory { get; } = factory;

    protected HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Factory.ResetDatabaseAsync();
        Client = Factory.CreateClient();
    }

    public Task DisposeAsync()
    {
        Client.Dispose();
        return Task.CompletedTask;
    }

    protected static async Task<TestApiResponse<T>> ReadSuccessAsync<T>(HttpResponseMessage response)
    {
        var payload = await response.Content.ReadFromJsonAsync<TestApiResponse<T>>(JsonOptions);
        Assert.NotNull(payload);
        Assert.True(payload.Success);
        Assert.False(string.IsNullOrWhiteSpace(payload.TraceId));
        return payload;
    }

    protected static async Task<TestApiErrorResponse> ReadErrorAsync(HttpResponseMessage response)
    {
        var payload = await response.Content.ReadFromJsonAsync<TestApiErrorResponse>(JsonOptions);
        Assert.NotNull(payload);
        Assert.False(payload.Success);
        Assert.NotNull(payload.Error);
        Assert.False(string.IsNullOrWhiteSpace(payload.TraceId));
        return payload;
    }

    // Tạo nhanh một Customer Active hợp lệ qua API làm dữ liệu nền cho test Contract/Submit/Pricing
    protected async Task<CustomerResponse> CreateActiveCustomerAsync(
        string code = "KH-2026-100",
        string name = "Cong ty Minh Phat")
    {
        var request = new CreateCustomerRequest(
            code,
            name,
            "0312345678",
            "TP.HCM",
            "Nguyen Van Minh",
            "sales@minhphat.vn");

        var response = await Client.PostAsJsonAsync("/api/customers", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await ReadSuccessAsync<CustomerResponse>(response);
        Assert.NotNull(body.Data);
        return body.Data;
    }

    // Tạo nhanh một Contract Draft đủ hoặc thiếu điều kiện CTR-02 qua API
    protected async Task<ContractDetailResponse> CreateDraftContractAsync(
        int customerId,
        string contractNo = "HD-2026-100",
        decimal totalValue = 850_000_000m,
        string? serviceTerms = "Dich vu van chuyen container tuyen Nam - Bac",
        bool includeAttachment = true)
    {
        IReadOnlyList<ContractAttachmentInput>? attachments = includeAttachment
            ? [new ContractAttachmentInput($"{contractNo}-draft.pdf", $"/storage/contracts/{contractNo}-draft.pdf")]
            : null;

        var request = new CreateContractRequest(
            contractNo,
            customerId,
            new DateOnly(2026, 6, 1),
            new DateOnly(2027, 5, 31),
            totalValue,
            "Net 30",
            serviceTerms,
            attachments);

        var response = await Client.PostAsJsonAsync("/api/contracts", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await ReadSuccessAsync<ContractDetailResponse>(response);
        Assert.NotNull(body.Data);
        return body.Data;
    }
}
