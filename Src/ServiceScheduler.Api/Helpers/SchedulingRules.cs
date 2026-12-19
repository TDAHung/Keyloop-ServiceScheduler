using System.Globalization;
using ModelContracts.Common;
using ModelContracts.DTOs.Availability;
using ModelContracts.Models;

namespace ServiceScheduler.Api.Helpers;

/// <summary>The booking rules as plain functions, with no database or HTTP code, so they can be tested on their
/// own. All intervals are half-open: [start, end).</summary>
public static class SchedulingRules
{
    /// <summary>Appointments start on this grid, measured in UTC.</summary>
    public const int SlotMinutes = 15;

    /// <summary>How far ahead an appointment can be booked.</summary>
    public const int MaxDaysAhead = 90;

    private static readonly TimeSpan Slot = TimeSpan.FromMinutes(SlotMinutes);

    /// <summary>Two intervals overlap when each starts before the other ends. Back-to-back intervals do not.</summary>
    public static bool Overlaps(DateTimeOffset startA, DateTimeOffset endA, DateTimeOffset startB, DateTimeOffset endB)
        => startA < endB && startB < endA;

    public static bool IsOnGrid(DateTimeOffset start)
        => start.UtcTicks % Slot.Ticks == 0;

    /// <summary>The calendar date an instant falls on at the dealership.</summary>
    public static DateOnly LocalDate(Dealership dealership, DateTimeOffset instant)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, TimeZoneOf(dealership)).DateTime);

    /// <summary>When the dealership opens and closes on one of its own calendar dates, as UTC instants. The opening
    /// hours are local times, so the window moves with daylight-saving changes.</summary>
    public static (DateTimeOffset OpensUtc, DateTimeOffset ClosesUtc) OpeningWindow(Dealership dealership, DateOnly localDate)
    {
        var zone = TimeZoneOf(dealership);

        return (ToUtc(localDate.ToDateTime(dealership.OpensAt), zone), ToUtc(localDate.ToDateTime(dealership.ClosesAt), zone));
    }

    /// <summary>Checks the start-time rules. Returns the broken rule and a sentence for the client, or null when
    /// the time is allowed.</summary>
    public static (ApiResponseErrorCode Code, string Detail)? CheckTime(
        Dealership dealership, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now)
    {
        if (!IsOnGrid(start))
            return (ApiResponseErrorCode.StartTimeOffGrid, $"{Format(start)} is not on a {SlotMinutes}-minute boundary.");

        if (start <= now)
            return (ApiResponseErrorCode.StartTimeInPast, $"{Format(start)} is not in the future.");

        if (start > now.AddDays(MaxDaysAhead))
            return (ApiResponseErrorCode.StartTimeTooFarAhead, $"The latest start time that can be booked now is {Format(now.AddDays(MaxDaysAhead))}.");

        var (opens, closes) = OpeningWindow(dealership, LocalDate(dealership, start));
        if (start < opens || end > closes)
        {
            return (ApiResponseErrorCode.OutsideOpeningHours,
                $"The dealership is open {dealership.OpensAt:HH\\:mm} to {dealership.ClosesAt:HH\\:mm} ({dealership.TimeZone}); "
                + $"the service would run from {Format(start)} to {Format(end)}.");
        }

        return null;
    }

    public static List<ServiceBay> FreeBays(
        IEnumerable<ServiceBay> bays, IReadOnlyCollection<Appointment> appointments, DateTimeOffset start, DateTimeOffset end)
        => [.. bays.Where(bay => !appointments.Any(a => a.ServiceBayId == bay.Id && Overlaps(a.StartUtc, a.EndUtc, start, end)))];

    public static List<Technician> FreeTechnicians(
        IEnumerable<Technician> technicians, IReadOnlyCollection<Appointment> appointments, DateTimeOffset start, DateTimeOffset end)
        => [.. technicians.Where(t => !appointments.Any(a => a.TechnicianId == t.Id && Overlaps(a.StartUtc, a.EndUtc, start, end)))];

    /// <summary>Bays are interchangeable, so the choice only has to be stable: the lowest ID.</summary>
    public static ServiceBay PickBay(IEnumerable<ServiceBay> freeBays)
        => freeBays.OrderBy(bay => bay.Id).First();

    /// <summary>The technician with the fewest booked minutes that day, so work is spread evenly.</summary>
    public static Technician PickTechnician(IEnumerable<Technician> freeTechnicians, IReadOnlyCollection<Appointment> dayAppointments)
        => freeTechnicians
            .OrderBy(t => dayAppointments.Where(a => a.TechnicianId == t.Id).Sum(a => (a.EndUtc - a.StartUtc).TotalMinutes))
            .ThenBy(t => t.Name, StringComparer.Ordinal)
            .ThenBy(t => t.Id)
            .First();

    /// <summary>Every start time on the grid, inside the opening window, that can still be booked: in the future,
    /// no more than <see cref="MaxDaysAhead"/> days ahead, with at least one bay and one technician free for the
    /// whole service.</summary>
    public static List<AvailabilitySlotDto> FreeSlots(
        DateTimeOffset opensUtc,
        DateTimeOffset closesUtc,
        int durationMinutes,
        IReadOnlyCollection<ServiceBay> bays,
        IReadOnlyCollection<Technician> technicians,
        IReadOnlyCollection<Appointment> appointments,
        DateTimeOffset now)
    {
        var slots = new List<AvailabilitySlotDto>();
        var latestStart = now.AddDays(MaxDaysAhead);

        for (var start = RoundUpToGrid(opensUtc); start.AddMinutes(durationMinutes) <= closesUtc; start += Slot)
        {
            if (start <= now || start > latestStart)
                continue;

            var end = start.AddMinutes(durationMinutes);
            var freeBays = FreeBays(bays, appointments, start, end).Count;
            var freeTechnicians = FreeTechnicians(technicians, appointments, start, end).Count;

            if (freeBays > 0 && freeTechnicians > 0)
                slots.Add(new AvailabilitySlotDto(start, end, freeBays, freeTechnicians));
        }

        return slots;
    }

    /// <summary>A time as error messages show it: UTC, to the second.</summary>
    public static string Format(DateTimeOffset instant)
        => instant.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static TimeZoneInfo TimeZoneOf(Dealership dealership)
        => TimeZoneInfo.FindSystemTimeZoneById(dealership.TimeZone);

    private static DateTimeOffset ToUtc(DateTime local, TimeZoneInfo zone)
    {
        // A local time inside the spring clock change does not exist; use the same time one hour later.
        if (zone.IsInvalidTime(local))
            local = local.AddHours(1);

        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }

    private static DateTimeOffset RoundUpToGrid(DateTimeOffset instant)
    {
        var remainder = instant.UtcTicks % Slot.Ticks;

        return remainder == 0 ? instant : instant.AddTicks(Slot.Ticks - remainder);
    }
}
