using System.Text;
using System.Text.Json;
using ModelContracts.Common;
using ModelContracts.DTOs.Appointments;
using ModelContracts.DTOs.Availability;

namespace ServiceScheduler.Api.Tests;

/// <summary>Calls the API over HTTP the way a client would. Responses are read with case-sensitive PascalCase
/// names, so a test fails if the API stops following its contract.</summary>
public sealed class ApiTestClient(HttpClient http)
{
    private static readonly JsonSerializerOptions Contract = new();

    public Task<ApiResult<AppointmentDto>> BookAsync(CreateAppointmentRequest request, string? idempotencyKey = null)
        => BookAsync(JsonSerializer.Serialize(request, Contract), idempotencyKey);

    public async Task<ApiResult<AppointmentDto>> BookAsync(string json, string? idempotencyKey = null)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/appointments");
        message.Content = new StringContent(json, Encoding.UTF8, "application/json");
        if (idempotencyKey is not null)
            message.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);

        using var response = await http.SendAsync(message);
        return await ReadAsync<AppointmentDto>(response);
    }

    public async Task<ApiResult<AppointmentDto>> GetAppointmentAsync(string id)
    {
        using var response = await http.GetAsync($"/api/appointments/{id}");
        return await ReadAsync<AppointmentDto>(response);
    }

    public async Task<ApiResult<AvailabilityDto>> GetAvailabilityAsync(string query)
    {
        using var response = await http.GetAsync($"/api/availability?{query}");
        return await ReadAsync<AvailabilityDto>(response);
    }

    private static async Task<ApiResult<T>> ReadAsync<T>(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        var body = JsonSerializer.Deserialize<ApiResponse<T>>(json, Contract)!;

        return new ApiResult<T>(
            (int)response.StatusCode,
            body,
            json,
            response.Headers.Location?.ToString(),
            response.Headers.TryGetValues("Idempotent-Replayed", out var replayed) ? replayed.Single() : null);
    }
}

public sealed record ApiResult<T>(int Status, ApiResponse<T> Body, string Json, string? Location, string? IdempotentReplayed)
{
    public ApiResponseErrorCode ErrorCode => (ApiResponseErrorCode)Body.Code;
}

public static class TestTimes
{
    /// <summary>A start time that can be booked today: on the grid, a few days ahead, and inside the opening hours
    /// of the seeded dealership (08:00 to 18:00 in London) in both winter and summer.</summary>
    public static DateTimeOffset FutureStart(int daysAhead = 14, int hourUtc = 10, int minute = 0)
        => new(DateTime.UtcNow.Date.AddDays(daysAhead).AddHours(hourUtc).AddMinutes(minute), TimeSpan.Zero);
}
