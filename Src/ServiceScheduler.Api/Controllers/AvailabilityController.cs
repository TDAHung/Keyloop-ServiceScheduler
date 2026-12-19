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
    /// <summary>List the free start times for one day</summary>
    /// <remarks>
    /// Returns every start time on the given day at which the dealership has at least one free service bay and one
    /// free qualified technician for the whole length of the service. Start times are 15 minutes apart and inside
    /// the dealership's opening hours. Times that are already in the past are left out.
    ///
    /// The date is a calendar day in the dealership's own time zone. The slots in the response are in UTC.
    ///
    /// **A guide only.** A slot shown here is not held. Another booking can take it before the client books it, so
    /// the booking request can still return 409.
    /// </remarks>
    /// <response code="200">The free start times (<c>Code</c> 0). If the day has none, <c>Slots</c> is empty and
    /// <c>Code</c> is 1.</response>
    /// <response code="400">The request is not valid (<c>Code</c> 1002): a parameter is missing or has the wrong
    /// format. <c>Date</c> must be <c>YYYY-MM-DD</c>.</response>
    /// <response code="422">The dealership or the service type does not exist (<c>Code</c> 1401).</response>
    /// <response code="500">An unexpected error (<c>Code</c> 1001). Use the <c>X-Trace-Id</c> response header to find
    /// it in the logs.</response>
    /// <response code="503">The database cannot be reached (<c>Code</c> 1101). Try again later.</response>
    [HttpGet]
    [ProducesResponseType<ApiResponse<AvailabilityDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<AvailabilityDto>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<AvailabilityDto>>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ApiResponse<AvailabilityDto>>(StatusCodes.Status500InternalServerError)]
    [ProducesResponseType<ApiResponse<AvailabilityDto>>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ApiResponse<AvailabilityDto>>> Get(
        [FromQuery] GetAvailabilityRequest request, CancellationToken cancellationToken)
    {
        var result = await _availabilityService.GetAsync(request, cancellationToken);

        return StatusCode(result.HttpStatusCode, result.ToApiResponse());
    }
}
