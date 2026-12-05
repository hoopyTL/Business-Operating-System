using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Common;
using QTKD.Api.DTOs.Customers;
using QTKD.Api.Services;

namespace QTKD.Api.Controllers;

[ApiController]
[Route("api/customers")]
public class CustomersController(ICustomerService customerService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<CustomerResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<CustomerResponse>>>> GetAll(
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        // Lấy danh sách khách hàng (có thể lọc theo trạng thái) và bọc theo chuẩn phản hồi chung
        var customers = await customerService.GetAllAsync(status, cancellationToken);
        return Ok(ApiResponse.Ok(
            customers,
            "Customers retrieved successfully.",
            HttpContext.TraceIdentifier));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<CustomerResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<CustomerResponse>>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        // Lấy thông tin chi tiết khách hàng theo Id
        var customer = await customerService.GetByIdAsync(id, cancellationToken);
        return Ok(ApiResponse.Ok(
            customer,
            "Customer retrieved successfully.",
            HttpContext.TraceIdentifier));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<CustomerResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<CustomerResponse>>> Create(
        [FromBody] CreateCustomerRequest request,
        CancellationToken cancellationToken)
    {
        // Tạo mới khách hàng và trả về HTTP 201 kèm Location header
        var created = await customerService.CreateAsync(request, cancellationToken);
        var response = ApiResponse.Ok(
            created,
            "Customer created successfully.",
            HttpContext.TraceIdentifier);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, response);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<CustomerResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<CustomerResponse>>> Update(
        int id,
        [FromBody] UpdateCustomerRequest request,
        CancellationToken cancellationToken)
    {
        // Cập nhật thông tin và trạng thái khách hàng
        var updated = await customerService.UpdateAsync(id, request, cancellationToken);
        return Ok(ApiResponse.Ok(
            updated,
            "Customer updated successfully.",
            HttpContext.TraceIdentifier));
    }
}
