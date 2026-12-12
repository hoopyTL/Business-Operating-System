using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using QTKD.Api.Domain.Enums;
using QTKD.Api.DTOs.Customers;
using QTKD.IntegrationTests.Infrastructure;

namespace QTKD.IntegrationTests;

// Integration tests cho phân hệ Customer (TC01, TC02 và các trường hợp biên)
public sealed class CustomersIntegrationTests(QtkdWebApplicationFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    [Trait("TestCase", "TC01")]
    public async Task TC01_CreateCustomer_ValidRequest_PersistsAndReadsBackFromApiAndDatabase()
    {
        // Arrange: chuẩn bị payload khách hàng Công ty Minh Phát hợp lệ
        var request = new CreateCustomerRequest(
            "KH-2026-001",
            "Cong ty Minh Phat",
            "0312345678",
            "123 Nguyen Van Linh, Quan 7, TP.HCM",
            "Nguyen Van Minh",
            "minh@minhphat.vn");

        // Act 1: gọi POST /api/customers
        var createResponse = await Client.PostAsJsonAsync("/api/customers", request);

        // Assert 1: HTTP 201 Created + nội dung JSON chuẩn
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.NotNull(createResponse.Headers.Location);

        var createdBody = await ReadSuccessAsync<CustomerResponse>(createResponse);
        Assert.NotNull(createdBody.Data);
        Assert.True(createdBody.Data.Id > 0);
        Assert.Equal("KH-2026-001", createdBody.Data.Code);
        Assert.Equal("Cong ty Minh Phat", createdBody.Data.Name);
        Assert.Equal(CustomerStatus.Active.ToString(), createdBody.Data.Status);

        // Act 2: đọc lại qua GET /api/customers/{id}
        var getResponse = await Client.GetAsync($"/api/customers/{createdBody.Data.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var fetchedBody = await ReadSuccessAsync<CustomerResponse>(getResponse);
        Assert.Equal(createdBody.Data.Id, fetchedBody.Data!.Id);
        Assert.Equal("Cong ty Minh Phat", fetchedBody.Data.Name);

        // Assert 3: kiểm tra trực tiếp bản ghi trong PostgreSQL qtkd_test
        var dbCustomer = await Factory.QueryDbAsync(db =>
            db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == createdBody.Data.Id));

        Assert.NotNull(dbCustomer);
        Assert.Equal("KH-2026-001", dbCustomer.Code);
        Assert.Equal("Cong ty Minh Phat", dbCustomer.Name);
        Assert.Equal("0312345678", dbCustomer.TaxCode);
        Assert.Equal(CustomerStatus.Active, dbCustomer.Status);
    }

    [Fact]
    [Trait("TestCase", "TC02")]
    public async Task TC02_CreateCustomer_MissingRequiredFields_Returns400AndDoesNotPersist()
    {
        // Arrange: gửi dữ liệu thiếu Code và Name (chỉ chứa khoảng trắng)
        var invalidPayload = """
            {
              "code": "   ",
              "name": "",
              "taxCode": "0312345678"
            }
            """;

        using var content = new StringContent(invalidPayload, Encoding.UTF8, "application/json");

        // Act
        var response = await Client.PostAsync("/api/customers", content);

        // Assert 1 & 2: HTTP 400 Bad Request + mã lỗi VALIDATION_ERROR kèm chi tiết từng trường
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errorBody = await ReadErrorAsync(response);
        Assert.Equal("VALIDATION_ERROR", errorBody.Error!.Code);
        Assert.Contains(errorBody.Error.Details, d => d.Field.Equals("code", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errorBody.Error.Details, d => d.Field.Equals("name", StringComparison.OrdinalIgnoreCase));

        // Assert 3: xác minh PostgreSQL không có bản ghi nào được chèn
        var customerCount = await Factory.QueryDbAsync(db => db.Customers.CountAsync());
        Assert.Equal(0, customerCount);
    }

    [Fact]
    public async Task CreateCustomer_DuplicateCodeCaseInsensitive_Returns409AndKeepsSingleRow()
    {
        // Arrange: tạo sẵn khách hàng KH-2026-001
        await CreateActiveCustomerAsync("KH-2026-001", "Cong ty Minh Phat");

        var duplicateRequest = new CreateCustomerRequest(
            "kh-2026-001",
            "Cong ty Khac",
            null,
            null,
            null,
            null);

        // Act
        var response = await Client.PostAsJsonAsync("/api/customers", duplicateRequest);

        // Assert: HTTP 409 Conflict và DB chỉ còn đúng 1 khách hàng
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var errorBody = await ReadErrorAsync(response);
        Assert.Equal("CUSTOMER_CODE_ALREADY_EXISTS", errorBody.Error!.Code);

        var count = await Factory.QueryDbAsync(db => db.Customers.CountAsync());
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task UpdateCustomer_ChangeStatusToSuspended_PersistsStatusInDatabase()
    {
        // Arrange
        var customer = await CreateActiveCustomerAsync("KH-2026-002", "Cong ty Bien Dong");
        var updateRequest = new UpdateCustomerRequest(
            customer.Code,
            "Cong ty Bien Dong Updated",
            customer.TaxCode,
            customer.Address,
            customer.Representative,
            customer.ContactInfo,
            CustomerStatus.Suspended.ToString());

        // Act
        var response = await Client.PutAsJsonAsync($"/api/customers/{customer.Id}", updateRequest);

        // Assert: HTTP 200 OK và trạng thái Suspended được lưu trong PostgreSQL
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadSuccessAsync<CustomerResponse>(response);
        Assert.Equal(CustomerStatus.Suspended.ToString(), body.Data!.Status);

        var dbCustomer = await Factory.QueryDbAsync(db =>
            db.Customers.AsNoTracking().FirstAsync(c => c.Id == customer.Id));
        Assert.Equal(CustomerStatus.Suspended, dbCustomer.Status);
        Assert.Equal("Cong ty Bien Dong Updated", dbCustomer.Name);
        Assert.NotNull(dbCustomer.UpdatedAt);
    }
}
