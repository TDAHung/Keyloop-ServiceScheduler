using ModelContracts.Common;
using ModelContracts.DTOs.Appointments;

namespace ServiceScheduler.Api.Services.Interfaces;

public interface IAppointmentService
{
    /// <summary>Books an appointment if a bay and a qualified technician are both free for the whole service.
    /// Returns <see cref="ApiResponseSuccessCode.Created"/> with the appointment, or
    /// <see cref="ApiResponseSuccessCode.Replayed"/> with the original appointment when
    /// <paramref name="idempotencyKey"/> was already used for the same request. A slot that is taken or a broken
    /// booking rule is returned as an error code, not thrown.</summary>
    Task<ServiceResponse<AppointmentDto>> BookAsync(
        CreateAppointmentRequest request, string? idempotencyKey, CancellationToken cancellationToken = default);

    /// <summary>Returns one appointment, or <see cref="ApiResponseErrorCode.NotFound"/>.</summary>
    Task<ServiceResponse<AppointmentDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
