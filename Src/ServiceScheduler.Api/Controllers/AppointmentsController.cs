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

    /// <summary>Books a service appointment. The server picks the bay and the technician.</summary>
    /// <remarks>Send an <c>Idempotency-Key</c> header to make a retry safe: the same key with the same body returns
    /// the original appointment with <c>Code</c> 5 and <c>Idempotent-Replayed: true</c>.</remarks>
    [HttpPost]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<AppointmentDto>>> Create(
        [FromBody] CreateAppointmentRequest request,
        [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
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

    /// <summary>Returns one appointment.</summary>
    [HttpGet("{Id}")]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<AppointmentDto>>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<AppointmentDto>>> GetById(
        [FromRoute(Name = "Id")] Guid id, CancellationToken cancellationToken)
    {
        var result = await _appointmentService.GetByIdAsync(id, cancellationToken);

        return StatusCode(result.HttpStatusCode, result.ToApiResponse());
    }
}
