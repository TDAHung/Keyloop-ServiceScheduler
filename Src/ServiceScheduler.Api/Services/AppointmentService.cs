using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentValidation;
using ModelContracts.Common;
using ModelContracts.DTOs.Appointments;
using ModelContracts.Models;
using ServiceScheduler.Api.Helpers;
using ServiceScheduler.Api.Helpers.Mappings;
using ServiceScheduler.Api.Models.Enums;
using ServiceScheduler.Api.Repositories.Interfaces;
using ServiceScheduler.Api.Services.Interfaces;
using ServiceScheduler.Api.Validators;

namespace ServiceScheduler.Api.Services;

public class AppointmentService(
    IAppointmentRepository _appointmentRepository,
    IDealershipRepository _dealershipRepository,
    IServiceTypeRepository _serviceTypeRepository,
    ICustomerRepository _customerRepository,
    IVehicleRepository _vehicleRepository,
    IServiceBayRepository _serviceBayRepository,
    ITechnicianRepository _technicianRepository,
    IIdempotencyRecordRepository _idempotencyRecordRepository,
    IValidator<CreateAppointmentRequest> _createAppointmentRequestValidator,
    TimeProvider _timeProvider,
    SchedulerMetrics _schedulerMetrics,
    ILogger<AppointmentService> _logger) : BaseService(_logger), IAppointmentService
{
    /// <summary>How many times a booking is written before the client is told the slot is contended.</summary>
    public const int MaxAttempts = 3;

    public const int IdempotencyKeyMaxLength = 64;

    private static readonly TimeSpan IdempotencyKeyLifetime = TimeSpan.FromHours(24);

    public async Task<ServiceResponse<AppointmentDto>> BookAsync(
        CreateAppointmentRequest request, string? idempotencyKey, CancellationToken cancellationToken = default)
    {
        var started = Stopwatch.GetTimestamp();

        var result = await TryBookAsync(request, idempotencyKey, cancellationToken);

        _schedulerMetrics.RecordBooking(result, idempotencyKey is not null, Stopwatch.GetElapsedTime(started));

        return result;
    }

    private async Task<ServiceResponse<AppointmentDto>> TryBookAsync(
        CreateAppointmentRequest request, string? idempotencyKey, CancellationToken cancellationToken)
    {
        try
        {
            var validation = await _createAppointmentRequestValidator.ValidateAsync(request, cancellationToken);
            if (!validation.IsValid)
            {
                return ServiceResponse<AppointmentDto>.SetError(
                    ApiResponseErrorCode.ValidationFailed, validation.ToDetailMessage());
            }

            if (idempotencyKey is not null && !IsValidIdempotencyKey(idempotencyKey))
            {
                return ServiceResponse<AppointmentDto>.SetError(
                    ApiResponseErrorCode.ValidationFailed,
                    $"Idempotency-Key: Idempotency-Key must be 1 to {IdempotencyKeyMaxLength} printable ASCII characters.");
            }

            var now = TruncateToMicroseconds(_timeProvider.GetUtcNow());
            var start = request.StartTime.ToUniversalTime();
            var idempotency = idempotencyKey is null ? null : new Idempotency(idempotencyKey, HashRequest(request, start));

            // A retry is answered before the rules are checked: the original booking stays valid even when its
            // start time has since passed.
            if (idempotency is not null && await FindEarlierResultAsync(idempotency, now, cancellationToken) is { } earlier)
                return earlier;

            var checkedRequest = await CheckRulesAsync(request, start, now, cancellationToken);

            return await checkedRequest.BindAsync(booking => ReserveAsync(booking, idempotency, now, cancellationToken));
        }
        catch (Exception ex)
        {
            return HandleException<AppointmentDto>(ex, ApiModule.Appointment, "Booking an appointment");
        }
    }

    public async Task<ServiceResponse<AppointmentDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var appointment = await _appointmentRepository.GetWithDetailsAsync(id, cancellationToken);

            return appointment is null
                ? ServiceResponse<AppointmentDto>.SetError(ApiResponseErrorCode.NotFound, $"Appointment {id} does not exist.")
                : ServiceResponse<AppointmentDto>.SetSuccess(appointment.ToDto());
        }
        catch (Exception ex)
        {
            return HandleException<AppointmentDto>(ex, ApiModule.Appointment, "Reading an appointment");
        }
    }

    /// <summary>Checks everything that does not depend on what other customers have booked: the references exist,
    /// the service type belongs to the dealership, the vehicle belongs to the customer, the time is allowed, and someone at the dealership can do the work.</summary>
    private async Task<ServiceResponse<BookingRequest>> CheckRulesAsync(
        CreateAppointmentRequest request, DateTimeOffset start, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var dealership = await _dealershipRepository.GetByIdAsync(request.DealershipId, cancellationToken);
        if (dealership is null)
        {
            return ServiceResponse<BookingRequest>.SetError(
                ApiResponseErrorCode.ReferenceNotFound, $"Dealership {request.DealershipId} does not exist.");
        }

        // A service type belongs to one dealership; another dealership's service type is treated as unknown here.
        var serviceType = await _serviceTypeRepository.GetByIdAsync(request.ServiceTypeId, cancellationToken);
        if (serviceType is null || serviceType.DealershipId != dealership.Id)
        {
            return ServiceResponse<BookingRequest>.SetError(
                ApiResponseErrorCode.ReferenceNotFound,
                $"Service type {request.ServiceTypeId} does not exist at dealership {dealership.Id}.");
        }

        var customer = await _customerRepository.GetByIdAsync(request.CustomerId, cancellationToken);
        if (customer is null)
        {
            return ServiceResponse<BookingRequest>.SetError(
                ApiResponseErrorCode.ReferenceNotFound, $"Customer {request.CustomerId} does not exist.");
        }

        var vehicle = await _vehicleRepository.GetByIdAsync(request.VehicleId, cancellationToken);
        if (vehicle is null)
        {
            return ServiceResponse<BookingRequest>.SetError(
                ApiResponseErrorCode.ReferenceNotFound, $"Vehicle {request.VehicleId} does not exist.");
        }

        if (vehicle.CustomerId != customer.Id)
        {
            return ServiceResponse<BookingRequest>.SetError(
                ApiResponseErrorCode.VehicleNotOwnedByCustomer, $"Vehicle {vehicle.Id} does not belong to customer {customer.Id}.");
        }

        var end = start.AddMinutes(serviceType.DurationMinutes);
        if (SchedulingRules.CheckTime(dealership, start, end, now) is { } brokenRule)
            return ServiceResponse<BookingRequest>.SetError(brokenRule.Code, brokenRule.Detail);

        var bays = await _serviceBayRepository.GetActiveAsync(dealership.Id, cancellationToken);
        var qualified = await _technicianRepository.GetQualifiedAsync(dealership.Id, serviceType.Id, cancellationToken);
        if (qualified.Count == 0)
        {
            return ServiceResponse<BookingRequest>.SetError(
                ApiResponseErrorCode.NoQualifiedTechnician,
                $"No technician at dealership {dealership.Id} is qualified for {serviceType.Code}.");
        }

        return ServiceResponse<BookingRequest>.SetSuccess(
            new BookingRequest(dealership, serviceType, customer, vehicle, start, end, bays, qualified));
    }

    /// <summary>Finds a free bay and a free qualified technician and saves the appointment. Another booking can take
    /// the same bay or technician between the look and the save; the database refuses the second one, and this
    /// method then looks again at what is still free, up to <see cref="MaxAttempts"/> times.</summary>
    private async Task<ServiceResponse<AppointmentDto>> ReserveAsync(
        BookingRequest booking, Idempotency? idempotency, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var (dealership, serviceType, customer, vehicle, start, end, bays, qualified) = booking;
        var slot = $"{SchedulingRules.Format(start)} to {SchedulingRules.Format(end)}";

        // The day's appointments answer both questions: who is free for the slot, and who has the lightest day.
        var (opens, closes) = SchedulingRules.OpeningWindow(dealership, SchedulingRules.LocalDate(dealership, start));

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            if (attempt > 1)
            {
                _schedulerMetrics.RecordBookingRetry();

                await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(20, 60) * attempt), cancellationToken);

                // The booking that won may have been the same request, sent twice at once.
                if (idempotency is not null && await FindEarlierResultAsync(idempotency, now, cancellationToken) is { } won)
                    return won;
            }

            if (await _appointmentRepository.IsVehicleBookedAsync(vehicle.Id, start, end, cancellationToken))
            {
                return ServiceResponse<AppointmentDto>.SetError(
                    ApiResponseErrorCode.VehicleAlreadyBooked, $"Vehicle {vehicle.Id} is already booked for {slot}.");
            }

            var dayAppointments = await _appointmentRepository.GetConfirmedOverlappingAsync(dealership.Id, opens, closes, cancellationToken);

            var freeBays = SchedulingRules.FreeBays(bays, dayAppointments, start, end);
            if (freeBays.Count == 0)
            {
                return ServiceResponse<AppointmentDto>.SetError(
                    ApiResponseErrorCode.NoBayAvailable, $"No service bay is free for {slot}.");
            }

            var freeTechnicians = SchedulingRules.FreeTechnicians(qualified, dayAppointments, start, end);
            if (freeTechnicians.Count == 0)
            {
                return ServiceResponse<AppointmentDto>.SetError(
                    ApiResponseErrorCode.NoQualifiedTechnicianAvailable, $"No qualified technician is free for {slot}.");
            }

            var bay = SchedulingRules.PickBay(freeBays);
            var technician = SchedulingRules.PickTechnician(freeTechnicians, dayAppointments);

            var appointment = new Appointment
            {
                Id = Guid.CreateVersion7(now),
                DealershipId = dealership.Id,
                CustomerId = customer.Id,
                VehicleId = vehicle.Id,
                ServiceTypeId = serviceType.Id,
                TechnicianId = technician.Id,
                ServiceBayId = bay.Id,
                StartUtc = start,
                EndUtc = end,
                Status = AppointmentStatus.Confirmed,
                CreatedAtUtc = now
            };
            var dto = appointment.ToDto(dealership, vehicle, serviceType, technician, bay);

            var saved = await _appointmentRepository.SaveBookingAsync(
                appointment, NewIdempotencyRecord(idempotency, dto, now), cancellationToken);

            switch (saved)
            {
                case BookingSaveResult.Saved:
                    _logger.LogInformation(
                        "Appointment {AppointmentId} booked at dealership {DealershipId}: bay {ServiceBayId}, technician {TechnicianId}, attempt {Attempt}",
                        appointment.Id, dealership.Id, bay.Id, technician.Id, attempt);
                    return ServiceResponse<AppointmentDto>.SetSuccess(dto, ApiResponseSuccessCode.Created);

                case BookingSaveResult.IdempotencyKeyInProgress:
                    return ServiceResponse<AppointmentDto>.SetError(ApiResponseErrorCode.IdempotencyKeyInProgress);

                case BookingSaveResult.LockTimedOut:
                    return ServiceResponse<AppointmentDto>.SetError(ApiResponseErrorCode.SlotContended);

                default:
                    // The bay, technician, vehicle or key was taken while this booking was being written.
                    _logger.LogInformation(
                        "Booking at dealership {DealershipId} lost a race ({Reason}) on attempt {Attempt}",
                        dealership.Id, saved, attempt);
                    break;
            }
        }

        return ServiceResponse<AppointmentDto>.SetError(ApiResponseErrorCode.SlotContended);
    }

    /// <summary>The answer already decided by an earlier request with the same key: the original appointment when
    /// the request is the same, an error when the key was used for a different request, or null when the key is new.</summary>
    private async Task<ServiceResponse<AppointmentDto>?> FindEarlierResultAsync(
        Idempotency idempotency, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var record = await _idempotencyRecordRepository.SelectFirstOrDefaultAsync(r => r, r => r.Key == idempotency.Key, cancellationToken);
        if (record is null)
            return null;

        if (record.ExpiresAtUtc <= now)
        {
            // The key can be used again once its record has expired.
            await _idempotencyRecordRepository.DeleteExpiredAsync(now, cancellationToken);
            return null;
        }

        if (!record.RequestHash.AsSpan().SequenceEqual(idempotency.RequestHash))
            return ServiceResponse<AppointmentDto>.SetError(ApiResponseErrorCode.IdempotencyKeyReused);

        var original = JsonSerializer.Deserialize<AppointmentDto>(record.ResponseBody)!;

        return ServiceResponse<AppointmentDto>.SetSuccess(original, ApiResponseSuccessCode.Replayed);
    }

    private static IdempotencyRecord? NewIdempotencyRecord(Idempotency? idempotency, AppointmentDto response, DateTimeOffset now)
        => idempotency is null
            ? null
            : new IdempotencyRecord
            {
                Key = idempotency.Key,
                RequestHash = idempotency.RequestHash,
                ResponseStatus = ApiResponseSuccessCode.Created.ToHttpStatusCode(),
                ResponseBody = JsonSerializer.Serialize(response),
                CreatedAtUtc = now,
                ExpiresAtUtc = now.Add(IdempotencyKeyLifetime)
            };

    /// <summary>A fingerprint of what the client asked for, so the same key with a different request is noticed.
    /// The start time is hashed as an instant, so <c>09:00Z</c> and <c>10:00+01:00</c> count as the same request.</summary>
    private static byte[] HashRequest(CreateAppointmentRequest request, DateTimeOffset startUtc)
        => SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{request.DealershipId:N}|{request.CustomerId:N}|{request.VehicleId:N}|{request.ServiceTypeId:N}|{startUtc.UtcTicks}"));

    private static bool IsValidIdempotencyKey(string key)
        => key.Length is >= 1 and <= IdempotencyKeyMaxLength && key.All(c => c is >= '!' and <= '~');

    /// <summary>PostgreSQL stores microseconds, so the time is cut to that precision before it is used. The
    /// response then shows exactly what a later read returns.</summary>
    private static DateTimeOffset TruncateToMicroseconds(DateTimeOffset instant)
        => instant.AddTicks(-(instant.Ticks % TimeSpan.TicksPerMicrosecond));

    /// <summary>A request that has passed every rule and now only needs a free bay and technician.</summary>
    private sealed record BookingRequest(
        Dealership Dealership,
        ServiceType ServiceType,
        Customer Customer,
        Vehicle Vehicle,
        DateTimeOffset Start,
        DateTimeOffset End,
        List<ServiceBay> Bays,
        List<Technician> QualifiedTechnicians);

    /// <summary>The client's <c>Idempotency-Key</c> and the fingerprint of the request it was sent with.</summary>
    private sealed record Idempotency(string Key, byte[] RequestHash);
}
