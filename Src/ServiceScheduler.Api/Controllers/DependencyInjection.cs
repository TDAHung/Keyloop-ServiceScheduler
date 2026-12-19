using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using ModelContracts.Common;
using ServiceScheduler.Api.Helpers;

namespace ServiceScheduler.Api.Controllers;

public static class DependencyInjection
{
    private const string ConversionFailedPrefix = "The JSON value could not be converted to";

    public static IServiceCollection AddApiControllers(this IServiceCollection services)
    {
        services.AddControllers()
            .AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions))
            .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = ValidationFailed);

        // The OpenAPI document is generated from these options, so it shows the same names as the real responses.
        services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));

        return services;
    }

    /// <summary>The API contract: PascalCase names exactly as the C# properties are declared, enums as their names,
    /// times in UTC.</summary>
    public static void ConfigureJson(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = null;
        options.Converters.Add(new JsonStringEnumConverter());
        options.Converters.Add(new UtcDateTimeOffsetJsonConverter());
    }

    /// <summary>Input that could not be read (malformed JSON, an ID that is not a GUID, a time without an offset)
    /// is answered with the same envelope as every other response: <c>400</c>, <c>Code</c> 1002, and the field
    /// named in <c>DetailMessage</c>.</summary>
    private static ObjectResult ValidationFailed(ActionContext context)
    {
        // When the body cannot be read, MVC also reports the action's body parameter as missing. That second error
        // names a C# parameter the client has never heard of, so it is left out.
        var bodyParameter = context.ActionDescriptor.Parameters
            .FirstOrDefault(parameter => parameter.BindingInfo?.BindingSource == BindingSource.Body)?.Name;

        var errors = context.ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 } && entry.Key != bodyParameter)
            .SelectMany(entry => entry.Value!.Errors.Select(error => $"{FieldName(entry.Key)}: {Message(error)}"));

        var result = ServiceResponse<object>.SetError(ApiResponseErrorCode.ValidationFailed, string.Join(" ", errors));

        return new ObjectResult(result.ToApiResponse()) { StatusCode = result.HttpStatusCode };
    }

    /// <summary>Errors in the JSON body are keyed by path (<c>$.StartTime</c>); the client knows the field as <c>StartTime</c>.</summary>
    private static string FieldName(string key)
        => key switch
        {
            "" or "$" => "Body",
            _ when key.StartsWith("$.", StringComparison.Ordinal) => key[2..],
            _ => key
        };

    private static string Message(ModelError error)
    {
        // The reader's own text for a wrong type names the C# type ("could not be converted to System.Guid").
        if (string.IsNullOrEmpty(error.ErrorMessage) || error.ErrorMessage.StartsWith(ConversionFailedPrefix, StringComparison.Ordinal))
            return "The value is not valid.";

        // The JSON reader appends "Path: $.X | LineNumber: 0 | BytePositionInLine: 51." The field is already named.
        var pathStart = error.ErrorMessage.IndexOf(" Path: ", StringComparison.Ordinal);

        return pathStart < 0 ? error.ErrorMessage : error.ErrorMessage[..pathStart];
    }
}
