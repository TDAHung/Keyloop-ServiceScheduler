using ModelContracts.DTOs.Appointments;
using ModelContracts.Models;

namespace ServiceScheduler.Api.Helpers.Mappings;

/// <summary>Entity → DTO. Only the fields in the API contract leave the service.</summary>
public static class AppointmentMappings
{
    /// <summary>Maps an appointment that was loaded with its related rows.</summary>
    public static AppointmentDto ToDto(this Appointment appointment)
        => appointment.ToDto(
            appointment.Dealership, appointment.Vehicle, appointment.ServiceType, appointment.Technician, appointment.ServiceBay);

    /// <summary>Maps an appointment whose related rows are held separately, as they are while it is being booked.</summary>
    public static AppointmentDto ToDto(
        this Appointment appointment,
        Dealership dealership,
        Vehicle vehicle,
        ServiceType serviceType,
        Technician technician,
        ServiceBay serviceBay)
        => new()
        {
            Id = appointment.Id,
            Status = appointment.Status.ToString(),
            StartTime = appointment.StartUtc,
            EndTime = appointment.EndUtc,
            Dealership = new DealershipSummaryDto(dealership.Id, dealership.TimeZone),
            Customer = new CustomerSummaryDto(appointment.CustomerId),
            Vehicle = new VehicleSummaryDto(vehicle.Id, vehicle.Vin),
            ServiceType = new ServiceTypeSummaryDto(serviceType.Id, serviceType.Code, serviceType.DurationMinutes),
            Technician = new TechnicianSummaryDto(technician.Id, technician.Name),
            ServiceBay = new ServiceBaySummaryDto(serviceBay.Id, serviceBay.Name),
            CreatedAt = appointment.CreatedAtUtc
        };
}
