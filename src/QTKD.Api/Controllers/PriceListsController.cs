using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Common;
using QTKD.Api.DTOs.Pricing;
using QTKD.Api.Services;

namespace QTKD.Api.Controllers;

[ApiController]
[Route("api/pricelists")]
public class PriceListsController(IPricingService pricingService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<PriceListResponse>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PriceListResponse>>>> GetAll(
        [FromQuery] int? customerId,
        [FromQuery] int? contractId,
        CancellationToken cancellationToken)
    {
        // Lấy danh sách bảng giá (hỗ trợ lọc theo customerId và contractId)
        var priceLists = await pricingService.GetAllPriceListsAsync(customerId, contractId, cancellationToken);
        return Ok(ApiResponse.Ok(
            priceLists,
            "Price lists retrieved successfully.",
            HttpContext.TraceIdentifier));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<PriceListDetailResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<PriceListDetailResponse>>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        // Lấy chi tiết một bảng giá kèm danh sách hạng mục dịch vụ
        var priceList = await pricingService.GetPriceListByIdAsync(id, cancellationToken);
        return Ok(ApiResponse.Ok(
            priceList,
            "Price list retrieved successfully.",
            HttpContext.TraceIdentifier));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<PriceListDetailResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<PriceListDetailResponse>>> Create(
        [FromBody] CreatePriceListRequest request,
        CancellationToken cancellationToken)
    {
        // Tạo mới bảng giá và trả về HTTP 201 kèm Location header
        var created = await pricingService.CreatePriceListAsync(request, cancellationToken);
        var response = ApiResponse.Ok(
            created,
            "Price list created successfully.",
            HttpContext.TraceIdentifier);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, response);
    }

    [HttpGet("{id:int}/items")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<PriceItemResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PriceItemResponse>>>> GetItems(
        int id,
        CancellationToken cancellationToken)
    {
        // Lấy danh sách hạng mục đơn giá thuộc bảng giá chỉ định
        var items = await pricingService.GetItemsAsync(id, cancellationToken);
        return Ok(ApiResponse.Ok(
            items,
            "Price items retrieved successfully.",
            HttpContext.TraceIdentifier));
    }

    [HttpPost("{id:int}/items")]
    [ProducesResponseType(typeof(ApiResponse<PriceItemResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<PriceItemResponse>>> AddItem(
        int id,
        [FromBody] CreatePriceItemRequest request,
        CancellationToken cancellationToken)
    {
        // Thêm hạng mục đơn giá mới vào bảng giá (kiểm tra tồn tại bảng giá, UnitPrice > 0 và không trùng ServiceCode)
        var created = await pricingService.AddItemAsync(id, request, cancellationToken);
        var response = ApiResponse.Ok(
            created,
            "Price item added successfully.",
            HttpContext.TraceIdentifier);

        return StatusCode(StatusCodes.Status201Created, response);
    }
}
