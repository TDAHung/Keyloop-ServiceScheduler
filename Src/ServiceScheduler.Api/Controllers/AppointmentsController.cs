using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using ModelContracts.Common;
using ModelContracts.DTOs.Appointments;
using ServiceScheduler.Api.Services.Interfaces;

namespace ServiceScheduler.Api.Controllers;

[ApiController]
[Route("api/appointments")]
[Produces("application/json")]
public class AppointmentsController(IAppointmentService _appointmentService) : ControllerBase
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";
    public const string IdempotentReplayedHeader = "Idempotent-Replayed";

    private const string IdempotencyKeyDescription =
        "Optional. Makes a retry safe. 1 to 64 printable ASCII characters with no spaces; a UUID is recommended. " +
        "A key is remembered for 24 hours.";

    /// <summary>Book a service appointment</summary>
    /// <remarks>
    /// Books one vehicle in for one service at a dealership. The client sends only the start time. The server picks
    /// a free service bay and a free technician who is qualified for the service type, and works out <c>EndTime</c>
    /// from the service type's duration. The booking is confirmed only if a bay and a technician are both free for
    /// the whole time.
    ///
    /// **Start time rules.** The start time must be in the future, at most 90 days ahead and on a 15-minute boundary
    /// (:00, :15, :30, :45), and the whole appointment must fit inside the dealership's opening hours.
    ///
    /// **Safe retries.** Send an <c>Idempotency-Key</c> header. Repeating the request with the same key and the same
    /// body does not book twice: it returns the original appointment with <c>Code</c> 5 and the response header
    /// <c>Idempotent-Replayed: true</c>.
    /// </remarks>
    /// <response code="201">The appointment is confirmed (<c>Code</c> 2), or it is the replay of an earlier request
    /// with the same <c>Idempotency-Key</c> (<c>Code</c> 5). The <c>Location</c> header holds the appointment's URL.</response>
    /// <response code="400">The request is not valid (<c>Code</c> 1002): a field is missing or has the wrong format,
    /// or the <c>Idempotency-Key</c> is not valid. <c>DetailMessage</c> names each field.</response>
    /// <response code="409">The time is not available. <c>Code</c> 1300: no service bay is free. 1301: no qualified
    /// technician is free. 1302: the vehicle already has an appointment at that time. 1303: other bookings took the
    /// slot while this one was being made; try again. 1304: a request with the same <c>Idempotency-Key</c> is still
    /// being processed.</response>
    /// <response code="422">The request breaks a booking rule. <c>Code</c> 1401: the dealership, customer, vehicle or
    /// service type does not exist. 1402: the vehicle does not belong to the customer. 1403: no technician at the
    /// dealership is qualified for the service type. 1404: the start time is in the past. 1405: it is more than 90
    /// days ahead. 1406: it is not on a 15-minute boundary. 1407: the appointment does not fit inside the opening
    /// hours. 1408: the <c>Idempotency-Key</c> was already used for a different request.</response>
    /// <response code="500">An unexpected error (<c>Code</c> 1001). Use the <c>X-Trace-Id</c> response header to find
    /// it in the logs.</response>
    /// <response code="503">The database cannot be reached (<c>Code</c> 1101). Try again later.</response>
    [HttpPost]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status500InternalServerError)]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ApiResponse<AppointmentDto>>> Create(
        [FromBody] CreateAppointmentRequest request,
        [FromHeader(Name = IdempotencyKeyHeader), Description(IdempotencyKeyDescription)] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var result = await _appointmentService.BookAsync(request, idempotencyKey, cancellationToken);

        if (result.Success)
        {
            Response.Headers.Location = $"/api/appointments/{result.Data.Id}";

            if (result.SuccessCode == ApiResponseSuccessCode.Replayed)
                Response.Headers[IdempotentReplayedHeader] = "true";
        }

        return StatusCode(result.HttpStatusCode, result.ToApiResponse());
    }

    /// <summary>Get an appointment by ID</summary>
    /// <remarks>
    /// Returns one appointment with its status, its start and end time in UTC, and the bay and technician the server
    /// assigned to it.
    /// </remarks>
    /// <response code="200">The appointment (<c>Code</c> 0).</response>
    /// <response code="400">The ID is not a valid UUID (<c>Code</c> 1002).</response>
    /// <response code="404">No appointment has this ID (<c>Code</c> 1003).</response>
    /// <response code="500">An unexpected error (<c>Code</c> 1001). Use the <c>X-Trace-Id</c> response header to find
    /// it in the logs.</response>
    /// <response code="503">The database cannot be reached (<c>Code</c> 1101). Try again later.</response>
    [HttpGet("{Id}")]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status500InternalServerError)]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ApiResponse<AppointmentDto>>> GetById(
        [FromRoute(Name = "Id"), Description("The appointment's ID, as returned in `Data.Id` when it was booked.")] Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _appointmentService.GetByIdAsync(id, cancellationToken);

        return StatusCode(result.HttpStatusCode, result.ToApiResponse());
    }
}
