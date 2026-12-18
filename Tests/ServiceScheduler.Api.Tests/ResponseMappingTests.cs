using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ServiceScheduler.Api.Extensions;
using ModelContracts.Common;

namespace ServiceScheduler.Api.Tests;

public class ResponseMappingTests
{
    private sealed record AppointmentDto(Guid Id, string Status);

    [Theory]
    [InlineData(ApiResponseErrorCode.ValidationFailed, 400)]
    [InlineData(ApiResponseErrorCode.NotFound, 404)]
    [InlineData(ApiResponseErrorCode.NoBayAvailable, 409)]
    [InlineData(ApiResponseErrorCode.NoQualifiedTechnicianAvailable, 409)]
    [InlineData(ApiResponseErrorCode.VehicleAlreadyBooked, 409)]
    [InlineData(ApiResponseErrorCode.SlotContended, 409)]
    [InlineData(ApiResponseErrorCode.IdempotencyKeyInProgress, 409)]
    [InlineData(ApiResponseErrorCode.BusinessRuleViolated, 422)]
    [InlineData(ApiResponseErrorCode.NoQualifiedTechnician, 422)]
    [InlineData(ApiResponseErrorCode.IdempotencyKeyReused, 422)]
    [InlineData(ApiResponseErrorCode.DatabaseUnavailable, 503)]
    [InlineData(ApiResponseErrorCode.RequestTimedOut, 503)]
    [InlineData(ApiResponseErrorCode.RequestCancelled, 499)]
    [InlineData(ApiResponseErrorCode.DatabaseError, 500)]
    [InlineData(ApiResponseErrorCode.AppointmentFailed, 500)]
    [InlineData(ApiResponseErrorCode.ExceptionError, 500)]
    public void Error_Codes_Map_To_Http_Status(ApiResponseErrorCode code, int expected)
        => Assert.Equal(expected, ServiceResponse<AppointmentDto>.SetError(code).ToApiResponse().HttpStatusCode);

    [Fact]
    public void Created_Service_Response_Becomes_201_With_Location_And_Envelope()
    {
        var dto = new AppointmentDto(Guid.NewGuid(), "Confirmed");
        var service = ServiceResponse<AppointmentDto>.SetSuccess(dto, ApiResponseSuccessCode.Created);

        var result = Assert.IsType<CreatedResult>(service.ToActionResult(a => $"/api/appointments/{a.Id}"));
        var body = Assert.IsType<ApiResponse<AppointmentDto>>(result.Value);

        Assert.Equal($"/api/appointments/{dto.Id}", result.Location);
        Assert.True(body.Success);
        Assert.Equal((int)ApiResponseSuccessCode.Created, body.Code);
        Assert.Equal("Resource created successfully.", body.Message);
        Assert.Same(dto, body.Data);
    }

    [Fact]
    public void Failure_Becomes_Error_Envelope_With_Description_And_Detail()
    {
        ServiceResponse<AppointmentDto> service = ApiResponseErrorCode.NoBayAvailable;

        var result = Assert.IsType<ObjectResult>(service.ToActionResult());
        var body = Assert.IsType<ApiResponse<AppointmentDto>>(result.Value);

        Assert.Equal(409, result.StatusCode);
        Assert.False(body.Success);
        Assert.Equal(1300, body.Code);
        Assert.Equal("No service bay is free for the requested time.", body.Message);
        Assert.Null(body.Data);
    }

    [Fact]
    public void Empty_Collection_Success_Is_Reported_As_No_Records()
    {
        var body = ServiceResponse<IReadOnlyList<AppointmentDto>>.SetSuccess([]).ToApiResponse();

        Assert.True(body.Success);
        Assert.Equal((int)ApiResponseSuccessCode.SuccessNoRecords, body.Code);
        Assert.Equal(200, body.HttpStatusCode);
    }

    [Fact]
    public void Custom_Success_Message_Replaces_The_Description()
    {
        var body = ServiceResponse<string>.SetSuccess("x", ApiResponseSuccessCode.Success, "Booked for 09:00").ToApiResponse();
        Assert.Equal("Booked for 09:00", body.Message);
    }

    [Fact]
    public void Map_Transforms_Success_And_Passes_Failure_Through()
    {
        var ok = ServiceResponse<int>.SetSuccess(2, ApiResponseSuccessCode.Created).Map(x => x * 10);
        var failed = ServiceResponse<int>.SetError(ApiResponseErrorCode.NotFound, "no such id").Map(x => x * 10);

        Assert.Equal(20, ok.Data);
        Assert.Equal(ApiResponseSuccessCode.Created, ok.SuccessCode);
        Assert.False(failed.Success);
        Assert.Equal(ApiResponseErrorCode.NotFound, failed.ErrorCode);
        Assert.Equal("no such id", failed.DetailMessage);
    }

    [Fact]
    public void Exceptions_Are_Classified_For_Postgres_And_Cancellation()
    {
        Assert.Equal(ApiResponseErrorCode.RequestCancelled, Classify(new OperationCanceledException()));
        Assert.Equal(ApiResponseErrorCode.DatabaseUnavailable, Classify(new NpgsqlException("connection refused")));
        Assert.Equal(ApiResponseErrorCode.Conflict, Classify(Postgres("23P01")));
        Assert.Equal(ApiResponseErrorCode.SlotContended, Classify(Postgres("55P03")));
        Assert.Equal(ApiResponseErrorCode.DatabaseError, Classify(Postgres("42P01")));
        Assert.Equal(ApiResponseErrorCode.Conflict, Classify(new DbUpdateException("save", Postgres("23P01"))));
        Assert.Equal(ApiResponseErrorCode.DatabaseUpdateFailed, Classify(new DbUpdateException("save", Postgres("42P01"))));
        Assert.Equal(ApiResponseErrorCode.AppointmentFailed, Classify(new ArgumentException(), ApiModule.Appointment));
        Assert.Equal(ApiResponseErrorCode.ExceptionError, Classify(new ArgumentException()));

        static ApiResponseErrorCode Classify(Exception ex, ApiModule module = ApiModule.Common)
            => (ApiResponseErrorCode)ApiResponse<object>.SetException(ex, module).Code;

        static PostgresException Postgres(string sqlState)
            => new("message", "ERROR", "ERROR", sqlState);
    }

    [Fact]
    public void Envelope_Serialises_As_Pascal_Case_Without_The_Exception()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNamingPolicy = null,
            Converters = { new JsonStringEnumConverter() }
        };
        var body = ApiResponse<AppointmentDto>.SetException(new InvalidOperationException("boom"));

        var json = JsonSerializer.Serialize(body, options);

        Assert.Equal(
            """{"Message":"An unhandled exception occurred.","DetailMessage":"boom","Success":false,"Code":1001,"Data":null}""",
            json);
    }
}

public class ApiPipelineTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Every_Response_Has_An_X_Trace_Id_Header()
    {
        var client = factory.CreateClient();

        var ok = await client.GetAsync("/openapi/v1.json");
        var notFound = await client.GetAsync("/api/does-not-exist");

        Assert.Equal(StatusCodes.Status200OK, (int)ok.StatusCode);
        Assert.Matches("^[0-9a-f]{32}$", Assert.Single(ok.Headers.GetValues("X-Trace-Id")));
        Assert.Matches("^[0-9a-f]{32}$", Assert.Single(notFound.Headers.GetValues("X-Trace-Id")));
    }
}
