using Microsoft.AspNetCore.Mvc;
using ModelContracts.Common;
using ModelContracts.DTOs.Availability;
using ServiceScheduler.Api.Services.Interfaces;

namespace ServiceScheduler.Api.Controllers;

[ApiController]
[Route("api/availability")]
[Produces("application/json")]
public class AvailabilityController(IAvailabilityService _availabilityService) : ControllerBase
{
    /// <summary>Lists the free start times for a dealership, service type and dealership-local date.</summary>
    /// <remarks>A guide only: a slot shown here can be taken by another booking before the client books it.</remarks>
    [HttpGet]
    [ProducesResponseType<ApiResponse<AvailabilityDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<AvailabilityDto>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<AvailabilityDto>>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<AvailabilityDto>>> Get(
        [FromQuery] GetAvailabilityRequest request, CancellationToken cancellationToken)
    {
        var result = await _availabilityService.GetAsync(request, cancellationToken);

        return StatusCode(result.HttpStatusCode, result.ToApiResponse());
    }
}
