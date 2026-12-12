using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using QTKD.Api.DTOs.Pricing;
using QTKD.IntegrationTests.Infrastructure;

namespace QTKD.IntegrationTests;

// Integration tests cho phân hệ Pricing (PriceList và PriceItem)
public sealed class PricingIntegrationTests(QtkdWebApplicationFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task CreatePriceListAndAddItems_ValidRequests_PersistsAndReadsBackFromDatabase()
    {
        // Arrange
        var customer = await CreateActiveCustomerAsync("KH-2026-001", "Cong ty Minh Phat");
        var contract = await CreateDraftContractAsync(customer.Id, "HD-2026-018");

        var createPriceList = new CreatePriceListRequest(
            "Bang gia Logistics 2026 - Minh Phat",
            customer.Id,
            contract.Id,
            new DateOnly(2026, 6, 1),
            new DateOnly(2027, 5, 31));

        // Act 1: tạo PriceList
        var listResponse = await Client.PostAsJsonAsync("/api/pricelists", createPriceList);
        Assert.Equal(HttpStatusCode.Created, listResponse.StatusCode);
        var listBody = await ReadSuccessAsync<PriceListDetailResponse>(listResponse);
        var priceListId = listBody.Data!.Id;

        // Act 2: thêm PriceItem hợp lệ
        var itemRequest = new CreatePriceItemRequest(
            "CONT-40FT",
            "Van chuyen container 40 feet",
            "Chuyen",
            14_500_000m);

        var itemResponse = await Client.PostAsJsonAsync($"/api/pricelists/{priceListId}/items", itemRequest);
        Assert.Equal(HttpStatusCode.Created, itemResponse.StatusCode);
        var itemBody = await ReadSuccessAsync<PriceItemResponse>(itemResponse);
        Assert.Equal(priceListId, itemBody.Data!.PriceListId);
        Assert.Equal("CONT-40FT", itemBody.Data.ServiceCode);
        Assert.Equal(14_500_000m, itemBody.Data.UnitPrice);

        // Act 3: đọc lại danh sách hạng mục qua GET /api/pricelists/{id}/items
        var getItemsResponse = await Client.GetAsync($"/api/pricelists/{priceListId}/items");
        Assert.Equal(HttpStatusCode.OK, getItemsResponse.StatusCode);
        var getItemsBody = await ReadSuccessAsync<IReadOnlyList<PriceItemResponse>>(getItemsResponse);
        Assert.Single(getItemsBody.Data!);

        // Assert DB: đối chiếu trực tiếp PostgreSQL
        var dbPriceList = await Factory.QueryDbAsync(db =>
            db.PriceLists
                .AsNoTracking()
                .Include(p => p.Items)
                .FirstOrDefaultAsync(p => p.Id == priceListId));

        Assert.NotNull(dbPriceList);
        Assert.Equal(customer.Id, dbPriceList.CustomerId);
        Assert.Equal(contract.Id, dbPriceList.ContractId);
        var dbItem = Assert.Single(dbPriceList.Items);
        Assert.Equal("CONT-40FT", dbItem.ServiceCode);
        Assert.Equal(14_500_000m, dbItem.UnitPrice);
    }

    [Fact]
    public async Task AddPriceItem_NonPositiveUnitPrice_Returns422AndDoesNotPersist()
    {
        // Arrange
        var listResponse = await Client.PostAsJsonAsync(
            "/api/pricelists",
            new CreatePriceListRequest("Bang gia Chuan 2026", null, null, new DateOnly(2026, 6, 1), null));
        Assert.Equal(HttpStatusCode.Created, listResponse.StatusCode);
        var priceListId = (await ReadSuccessAsync<PriceListDetailResponse>(listResponse)).Data!.Id;

        // Act
        var response = await Client.PostAsJsonAsync(
            $"/api/pricelists/{priceListId}/items",
            new CreatePriceItemRequest("CONT-20FT", "Van chuyen container 20ft", "Chuyen", 0m));

        // Assert: HTTP 422 INVALID_UNIT_PRICE và không lưu vào DB
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errorBody = await ReadErrorAsync(response);
        Assert.Equal("INVALID_UNIT_PRICE", errorBody.Error!.Code);

        var itemCount = await Factory.QueryDbAsync(db => db.PriceItems.CountAsync());
        Assert.Equal(0, itemCount);
    }

    [Fact]
    public async Task AddPriceItem_NonExistentPriceList_Returns404()
    {
        // Act
        var response = await Client.PostAsJsonAsync(
            "/api/pricelists/99999/items",
            new CreatePriceItemRequest("CONT-20FT", "Van chuyen container 20ft", "Chuyen", 8_000_000m));

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var errorBody = await ReadErrorAsync(response);
        Assert.Equal("PRICE_LIST_NOT_FOUND", errorBody.Error!.Code);
    }

    [Fact]
    public async Task CreatePriceList_MissingEffectiveDate_Returns400ValidationErrorAndDoesNotPersist()
    {
        // Arrange: kiểm chứng bản vá Lỗi 2a — bỏ trống effectiveDate (mặc định DateOnly = 0001-01-01)
        const string payload = """
            {
              "name": "Bang gia thieu ngay hieu luc"
            }
            """;

        using var content = new StringContent(payload, Encoding.UTF8, "application/json");

        // Act
        var response = await Client.PostAsync("/api/pricelists", content);

        // Assert: trả 400 VALIDATION_ERROR và không chèn bản ghi 0001-01-01 vào DB
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errorBody = await ReadErrorAsync(response);
        Assert.Equal("VALIDATION_ERROR", errorBody.Error!.Code);
        Assert.Contains(errorBody.Error.Details, d => d.Field.Equals("effectiveDate", StringComparison.OrdinalIgnoreCase));

        var count = await Factory.QueryDbAsync(db => db.PriceLists.CountAsync());
        Assert.Equal(0, count);
    }
}
