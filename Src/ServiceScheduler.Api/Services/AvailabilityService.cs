using System.Diagnostics;
using FluentValidation;
using ModelContracts.Common;
using ModelContracts.DTOs.Availability;
using ServiceScheduler.Api.Helpers;
using ServiceScheduler.Api.Repositories.Interfaces;
using ServiceScheduler.Api.Services.Interfaces;
using ServiceScheduler.Api.Validators;

namespace ServiceScheduler.Api.Services;

public class AvailabilityService(
    IAppointmentRepository _appointmentRepository,
    IDealershipRepository _dealershipRepository,
    IServiceTypeRepository _serviceTypeRepository,
    IServiceBayRepository _serviceBayRepository,
    ITechnicianRepository _technicianRepository,
    IValidator<GetAvailabilityRequest> _getAvailabilityRequestValidator,
    TimeProvider _timeProvider,
    SchedulerMetrics _schedulerMetrics,
    ILogger<AvailabilityService> _logger) : BaseService(_logger), IAvailabilityService
{
    public async Task<ServiceResponse<AvailabilityDto>> GetAsync(
        GetAvailabilityRequest request, CancellationToken cancellationToken = default)
    {
        var started = Stopwatch.GetTimestamp();

        var result = await TryGetAsync(request, cancellationToken);

        _schedulerMetrics.RecordAvailability(result, Stopwatch.GetElapsedTime(started));

        return result;
    }

    private async Task<ServiceResponse<AvailabilityDto>> TryGetAsync(
        GetAvailabilityRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var validation = await _getAvailabilityRequestValidator.ValidateAsync(request, cancellationToken);
            if (!validation.IsValid)
            {
                return ServiceResponse<AvailabilityDto>.SetError(
                    ApiResponseErrorCode.ValidationFailed, validation.ToDetailMessage());
            }

            var date = request.Date!.Value;

            var dealership = await _dealershipRepository.GetByIdAsync(request.DealershipId, cancellationToken);
            if (dealership is null)
            {
                return ServiceResponse<AvailabilityDto>.SetError(
                    ApiResponseErrorCode.ReferenceNotFound, $"Dealership {request.DealershipId} does not exist.");
            }

            // A service type belongs to one dealership; another dealership's service type is treated as unknown here.
            var serviceType = await _serviceTypeRepository.GetByIdAsync(request.ServiceTypeId, cancellationToken);
            if (serviceType is null || serviceType.DealershipId != dealership.Id)
            {
                return ServiceResponse<AvailabilityDto>.SetError(
                    ApiResponseErrorCode.ReferenceNotFound,
                    $"Service type {request.ServiceTypeId} does not exist at dealership {dealership.Id}.");
            }

            var (opens, closes) = SchedulingRules.OpeningWindow(dealership, date);

            var bays = await _serviceBayRepository.GetActiveAsync(dealership.Id, cancellationToken);
            var qualified = await _technicianRepository.GetQualifiedAsync(dealership.Id, serviceType.Id, cancellationToken);
            var dayAppointments = await _appointmentRepository.GetConfirmedOverlappingAsync(dealership.Id, opens, closes, cancellationToken);

            var slots = SchedulingRules.FreeSlots(
                opens, closes, serviceType.DurationMinutes, bays, qualified, dayAppointments, _timeProvider.GetUtcNow());

            var availability = new AvailabilityDto
            {
                DealershipId = dealership.Id,
                ServiceTypeId = serviceType.Id,
                Date = date,
                TimeZone = dealership.TimeZone,
                DurationMinutes = serviceType.DurationMinutes,
                Slots = slots
            };

            // The list sits inside the result, so "nothing free" is reported here and not by the envelope.
            return ServiceResponse<AvailabilityDto>.SetSuccess(
                availability, slots.Count == 0 ? ApiResponseSuccessCode.SuccessNoRecords : ApiResponseSuccessCode.Success);
        }
        catch (Exception ex)
        {
            return HandleException<AvailabilityDto>(ex, ApiModule.Availability, "Reading availability");
        }
    }
}
