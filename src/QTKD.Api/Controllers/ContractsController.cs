using Microsoft.AspNetCore.Mvc;
using QTKD.Api.DTOs.Contracts;
using QTKD.Api.Services;

namespace QTKD.Api.Controllers;

[ApiController]
[Route("api/contracts")]
public class ContractsController(IContractService contractService) : ControllerBase
{
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ContractDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContractDetailResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var contract = await contractService.GetByIdAsync(id, cancellationToken);
        if (contract is null)
        {
            return NotFound(new { error = $"Contract with id {id} was not found." });
        }

        return Ok(contract);
    }
}
