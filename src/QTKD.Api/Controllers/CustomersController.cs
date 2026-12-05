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
    public async Task<ActionResult<ApiResponse<IReadOnlyList<CustomerResponse>>>> GetAll(CancellationToken cancellationToken)
    {
        var customers = await customerService.GetAllAsync(cancellationToken);
        return Ok(ApiResponse.Ok(
            customers,
            "Customers retrieved successfully.",
            HttpContext.TraceIdentifier));
    }
}
