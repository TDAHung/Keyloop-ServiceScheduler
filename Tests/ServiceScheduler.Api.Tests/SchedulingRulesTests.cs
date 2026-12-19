using ModelContracts.Common;
using ModelContracts.Models;
using ServiceScheduler.Api.Helpers;

namespace ServiceScheduler.Api.Tests;

/// <summary>The booking rules on their own: no database, no HTTP.</summary>
public class SchedulingRulesTests
{
    // A Monday in winter: London is on UTC, so 08:00 to 18:00 local is 08:00 to 18:00 UTC.
    private static readonly DateOnly WinterDay = new(2027, 1, 11);
    private static readonly DateTimeOffset Now = new(2027, 1, 4, 12, 0, 0, TimeSpan.Zero);

    private static readonly Dealership London = new()
    {
        Id = Guid.NewGuid(),
        Name = "North",
        TimeZone = "Europe/London",
        OpensAt = new TimeOnly(8, 0),
        ClosesAt = new TimeOnly(18, 0)
    };

    [Theory]
    [InlineData(9, 0, 10, 0, true)]    // the same slot
    [InlineData(9, 30, 10, 30, true)]  // starts inside
    [InlineData(8, 30, 9, 15, true)]   // ends inside
    [InlineData(10, 0, 11, 0, false)]  // starts as the other ends
    [InlineData(8, 0, 9, 0, false)]    // ends as the other starts
    public void Intervals_Overlap_Only_When_They_Share_Time(int startHour, int startMinute, int endHour, int endMinute, bool expected)
        => Assert.Equal(expected, SchedulingRules.Overlaps(At(9), At(10), At(startHour, startMinute), At(endHour, endMinute)));

    [Theory]
    [InlineData("2027-01-11T09:00:00Z", true)]
    [InlineData("2027-01-11T09:45:00Z", true)]
    [InlineData("2027-01-11T16:15:00+07:00", true)]
    [InlineData("2027-01-11T09:10:00Z", false)]
    [InlineData("2027-01-11T09:00:30Z", false)]
    public void Start_Time_Must_Be_On_The_15_Minute_Grid(string start, bool expected)
        => Assert.Equal(expected, SchedulingRules.IsOnGrid(DateTimeOffset.Parse(start)));

    [Fact]
    public void Opening_Window_Follows_Daylight_Saving_Time()
    {
        var winter = SchedulingRules.OpeningWindow(London, WinterDay);
        var summer = SchedulingRules.OpeningWindow(London, new DateOnly(2027, 7, 12));

        Assert.Equal(At(8), winter.OpensUtc);
        Assert.Equal(At(18), winter.ClosesUtc);
        // British Summer Time is UTC+1, so 08:00 local is 07:00 UTC.
        Assert.Equal(new DateTimeOffset(2027, 7, 12, 7, 0, 0, TimeSpan.Zero), summer.OpensUtc);
        Assert.Equal(new DateTimeOffset(2027, 7, 12, 17, 0, 0, TimeSpan.Zero), summer.ClosesUtc);
    }

    [Fact]
    public void Local_Date_Is_The_Dealership_Date_Not_The_Utc_Date()
    {
        var sydney = new Dealership
        {
            Id = Guid.NewGuid(),
            Name = "Sydney",
            TimeZone = "Australia/Sydney",
            OpensAt = new TimeOnly(8, 0),
            ClosesAt = new TimeOnly(18, 0)
        };

        // 22:00 UTC on the 10th is already the morning of the 11th in Sydney.
        var instant = new DateTimeOffset(2027, 1, 10, 22, 0, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2027, 1, 11), SchedulingRules.LocalDate(sydney, instant));
        Assert.Null(SchedulingRules.CheckTime(sydney, instant, instant.AddHours(1), Now));
    }

    [Fact]
    public void A_Time_Inside_Opening_Hours_Is_Allowed()
        => Assert.Null(SchedulingRules.CheckTime(London, At(9), At(10), Now));

    [Fact]
    public void An_Appointment_May_Start_At_Opening_And_End_At_Closing()
    {
        Assert.Null(SchedulingRules.CheckTime(London, At(8), At(9), Now));
        Assert.Null(SchedulingRules.CheckTime(London, At(17), At(18), Now));
    }

    [Theory]
    [InlineData("2027-01-11T09:10:00Z", 60, ApiResponseErrorCode.StartTimeOffGrid)]
    [InlineData("2027-01-04T12:00:00Z", 60, ApiResponseErrorCode.StartTimeInPast)]      // exactly now
    [InlineData("2027-01-04T09:00:00Z", 60, ApiResponseErrorCode.StartTimeInPast)]
    [InlineData("2027-04-05T09:00:00Z", 60, ApiResponseErrorCode.StartTimeTooFarAhead)] // 91 days ahead
    [InlineData("2027-01-11T07:45:00Z", 60, ApiResponseErrorCode.OutsideOpeningHours)]  // before opening
    [InlineData("2027-01-11T17:30:00Z", 60, ApiResponseErrorCode.OutsideOpeningHours)]  // ends after closing
    [InlineData("2027-01-11T18:00:00Z", 60, ApiResponseErrorCode.OutsideOpeningHours)]  // starts at closing
    public void A_Broken_Time_Rule_Is_Reported_With_Its_Code(string start, int durationMinutes, ApiResponseErrorCode expected)
    {
        var startTime = DateTimeOffset.Parse(start);

        var broken = SchedulingRules.CheckTime(London, startTime, startTime.AddMinutes(durationMinutes), Now);

        Assert.NotNull(broken);
        Assert.Equal(expected, broken.Value.Code);
        Assert.NotEmpty(broken.Value.Detail);
    }

    [Fact]
    public void A_Bay_Or_Technician_Is_Free_Only_If_Nothing_Overlaps_The_Whole_Slot()
    {
        var (bayA, bayB) = (NewBay("Bay A"), NewBay("Bay B"));
        var (alex, billie) = (NewTechnician("Alex"), NewTechnician("Billie"));
        Appointment[] appointments = [NewAppointment(bayA, alex, At(9), At(10))];

        Assert.Equal([bayB], SchedulingRules.FreeBays([bayA, bayB], appointments, At(9, 30), At(10, 30)));
        Assert.Equal([billie], SchedulingRules.FreeTechnicians([alex, billie], appointments, At(9, 30), At(10, 30)));
        // Back to back: the first appointment has ended.
        Assert.Equal([bayA, bayB], SchedulingRules.FreeBays([bayA, bayB], appointments, At(10), At(11)));
        Assert.Equal([alex, billie], SchedulingRules.FreeTechnicians([alex, billie], appointments, At(10), At(11)));
    }

    [Fact]
    public void The_Technician_With_The_Lightest_Day_Is_Picked()
    {
        var bay = NewBay("Bay A");
        var (alex, billie) = (NewTechnician("Alex"), NewTechnician("Billie"));
        Appointment[] day =
        [
            NewAppointment(bay, alex, At(8), At(10)),    // Alex: 120 minutes
            NewAppointment(bay, billie, At(10), At(11))  // Billie: 60 minutes
        ];

        Assert.Same(billie, SchedulingRules.PickTechnician([alex, billie], day));
        // With an equal load the choice is by name, so it is always the same.
        Assert.Same(alex, SchedulingRules.PickTechnician([billie, alex], []));
    }

    [Fact]
    public void The_Bay_With_The_Lowest_Id_Is_Picked()
    {
        var low = new ServiceBay { Id = new Guid("00000000-0000-7000-8000-000000000001"), DealershipId = London.Id, Name = "Z" };
        var high = new ServiceBay { Id = new Guid("00000000-0000-7000-8000-000000000002"), DealershipId = London.Id, Name = "A" };

        Assert.Same(low, SchedulingRules.PickBay([high, low]));
    }

    [Fact]
    public void Free_Slots_Cover_Every_Grid_Start_That_Fits_Inside_Opening_Hours()
    {
        var slots = SchedulingRules.FreeSlots(At(8), At(18), 60, [NewBay("Bay A")], [NewTechnician("Alex")], [], Now);

        // 08:00, 08:15, ... 17:00: the last start that still ends by 18:00.
        Assert.Equal(37, slots.Count);
        Assert.Equal(At(8), slots[0].StartTime);
        Assert.Equal(At(9), slots[0].EndTime);
        Assert.Equal(At(17), slots[^1].StartTime);
        Assert.All(slots, slot => Assert.Equal((1, 1), (slot.AvailableBays, slot.AvailableTechnicians)));
    }

    [Fact]
    public void Free_Slots_Leave_Out_Times_With_No_Bay_Or_No_Technician()
    {
        var (bayA, bayB) = (NewBay("Bay A"), NewBay("Bay B"));
        var alex = NewTechnician("Alex");
        // Two bays but one technician: while Alex works 09:00 to 10:00, nothing can start between 08:15 and 09:45.
        Appointment[] appointments = [NewAppointment(bayA, alex, At(9), At(10))];

        var starts = SchedulingRules.FreeSlots(At(8), At(12), 60, [bayA, bayB], [alex], appointments, Now)
            .Select(slot => slot.StartTime)
            .ToList();

        Assert.Equal([At(8), At(10), At(10, 15), At(10, 30), At(10, 45), At(11)], starts);
    }

    [Fact]
    public void Free_Slots_Count_What_Is_Left()
    {
        var (bayA, bayB) = (NewBay("Bay A"), NewBay("Bay B"));
        var (alex, billie) = (NewTechnician("Alex"), NewTechnician("Billie"));
        Appointment[] appointments = [NewAppointment(bayA, alex, At(9), At(10))];

        var slots = SchedulingRules.FreeSlots(At(8), At(12), 60, [bayA, bayB], [alex, billie], appointments, Now);

        var atNine = Assert.Single(slots, slot => slot.StartTime == At(9));
        var atTen = Assert.Single(slots, slot => slot.StartTime == At(10));
        Assert.Equal((1, 1), (atNine.AvailableBays, atNine.AvailableTechnicians));
        Assert.Equal((2, 2), (atTen.AvailableBays, atTen.AvailableTechnicians));
    }

    [Fact]
    public void Free_Slots_Leave_Out_Times_That_Can_No_Longer_Be_Booked()
    {
        var now = At(9, 50);

        var slots = SchedulingRules.FreeSlots(At(8), At(12), 60, [NewBay("Bay A")], [NewTechnician("Alex")], [], now);

        Assert.Equal(At(10), slots[0].StartTime);
        Assert.Empty(SchedulingRules.FreeSlots(At(8), At(12), 60, [NewBay("Bay A")], [NewTechnician("Alex")], [], now.AddDays(-200)));
    }

    private static DateTimeOffset At(int hour, int minute = 0)
        => new(WinterDay.ToDateTime(new TimeOnly(hour, minute)), TimeSpan.Zero);

    private static ServiceBay NewBay(string name)
        => new() { Id = Guid.CreateVersion7(), DealershipId = London.Id, Name = name };

    private static Technician NewTechnician(string name)
        => new() { Id = Guid.CreateVersion7(), DealershipId = London.Id, Name = name };

    private static Appointment NewAppointment(ServiceBay bay, Technician technician, DateTimeOffset start, DateTimeOffset end)
        => new()
        {
            Id = Guid.CreateVersion7(),
            DealershipId = London.Id,
            ServiceBayId = bay.Id,
            TechnicianId = technician.Id,
            StartUtc = start,
            EndUtc = end
        };
}
