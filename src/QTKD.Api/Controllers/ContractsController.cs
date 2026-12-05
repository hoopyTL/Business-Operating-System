using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using QTKD.Api.Common;
using QTKD.Api.DTOs.Contracts;
using QTKD.Api.Services;

namespace QTKD.Api.Controllers;

[ApiController]
[Route("api/contracts")]
public class ContractsController(IContractService contractService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ContractSummaryResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ContractSummaryResponse>>>> GetAll(
        [FromQuery] int? customerId,
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        // Lấy danh sách hợp đồng (hỗ trợ lọc theo customerId và status)
        var contracts = await contractService.GetAllAsync(customerId, status, cancellationToken);
        return Ok(ApiResponse.Ok(
            contracts,
            "Contracts retrieved successfully.",
            HttpContext.TraceIdentifier));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<ContractDetailResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ContractDetailResponse>>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        // Lấy chi tiết hợp đồng (nếu không tồn tại service ném NotFoundException)
        var contract = await contractService.GetByIdAsync(id, cancellationToken);
        return Ok(ApiResponse.Ok(
            contract,
            "Contract retrieved successfully.",
            HttpContext.TraceIdentifier));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<ContractDetailResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<ContractDetailResponse>>> Create(
        [FromBody] CreateContractRequest request,
        CancellationToken cancellationToken)
    {
        // Tạo hợp đồng mới ở trạng thái Draft và trả về HTTP 201 kèm Location header
        var created = await contractService.CreateAsync(request, cancellationToken);
        var response = ApiResponse.Ok(
            created,
            "Contract created successfully.",
            HttpContext.TraceIdentifier);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, response);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<ContractDetailResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<ContractDetailResponse>>> Update(
        int id,
        [FromBody] UpdateContractRequest request,
        CancellationToken cancellationToken)
    {
        // Cập nhật hợp đồng (chỉ cho phép ở Draft/RevisionRequested theo CTR-01; chặn CTR-03)
        var updated = await contractService.UpdateAsync(id, request, cancellationToken);
        return Ok(ApiResponse.Ok(
            updated,
            "Contract updated successfully.",
            HttpContext.TraceIdentifier));
    }

    [HttpPost("{id:int}/attachments")]
    [ProducesResponseType(typeof(ApiResponse<ContractAttachmentResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<ContractAttachmentResponse>>> AddAttachment(
        int id,
        [FromBody] AddContractAttachmentRequest request,
        CancellationToken cancellationToken)
    {
        // Bổ sung tệp đính kèm cho hợp đồng (cưỡng chế CTR-01)
        var created = await contractService.AddAttachmentAsync(id, request, cancellationToken);
        var response = ApiResponse.Ok(
            created,
            "Contract attachment added successfully.",
            HttpContext.TraceIdentifier);

        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpDelete("{id:int}/attachments/{attachmentId:int}")]
    [ProducesResponseType(typeof(ApiResponse<object?>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<object?>>> DeleteAttachment(
        int id,
        int attachmentId,
        CancellationToken cancellationToken)
    {
        // Xóa tệp đính kèm khỏi hợp đồng (cưỡng chế CTR-01)
        await contractService.DeleteAttachmentAsync(id, attachmentId, cancellationToken);
        return Ok(ApiResponse.Ok<object?>(
            null,
            "Contract attachment deleted successfully.",
            HttpContext.TraceIdentifier));
    }

    [HttpPost("{id:int}/submit")]
    [ProducesResponseType(typeof(ApiResponse<SubmitContractResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<SubmitContractResponse>>> Submit(
        int id,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SubmitContractRequest? request,
        CancellationToken cancellationToken)
    {
        // Gửi hợp đồng trình duyệt theo US03 (kiểm tra CTR-02, CTR-03 và chống gửi lặp)
        var result = await contractService.SubmitAsync(id, idempotencyKey, request, cancellationToken);
        var message = result.IsIdempotentReplay
            ? "Contract was already submitted with the same submission key (idempotent replay)."
            : "Contract submitted for approval successfully.";

        return Ok(ApiResponse.Ok(result, message, HttpContext.TraceIdentifier));
    }
}
