using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Common;
using QTKD.Api.DTOs.Contracts;
using QTKD.Api.Services;

namespace QTKD.Api.Controllers;

[ApiController]
[Route("api/contracts")]
public class ContractsController(IContractService contractService) : ControllerBase
{
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<ContractDetailResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ContractDetailResponse>>> GetById(int id, CancellationToken cancellationToken)
    {
        var contract = await contractService.GetByIdAsync(id, cancellationToken);
        return Ok(ApiResponse.Ok(
            contract,
            "Contract retrieved successfully.",
            HttpContext.TraceIdentifier));
    }
}
