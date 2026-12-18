using System.Collections.Concurrent;
using System.ComponentModel;
using System.Reflection;

namespace ModelContracts.Common;

/// <remarks>HTTP statuses are plain numbers so this library does not depend on ASP.NET Core.</remarks>
public static class ApiResponseCodeExtensions
{
    private static readonly ConcurrentDictionary<Enum, string> Descriptions = new();

    /// <summary>The <see cref="DescriptionAttribute"/> text of an enum value, or its name when it has none.</summary>
    public static string GetDescription(this Enum value)
        => Descriptions.GetOrAdd(value, static v =>
            v.GetType().GetField(v.ToString())?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? v.ToString());

    /// <summary>Whether an empty result should be reported with a different code (only plain <c>Success</c>).</summary>
    public static bool HasEmptyResponse(this ApiResponseSuccessCode code)
        => code == ApiResponseSuccessCode.Success;

    /// <summary>The code and message used when a success carries an empty collection.</summary>
    public static (ApiResponseSuccessCode Code, string Message) GetEmptyResponseInfo(this ApiResponseSuccessCode code)
        => (ApiResponseSuccessCode.SuccessNoRecords, ApiResponseSuccessCode.SuccessNoRecords.GetDescription());

    public static int ToHttpStatusCode(this ApiResponseSuccessCode code) => code switch
    {
        ApiResponseSuccessCode.Created => 201,
        ApiResponseSuccessCode.Replayed => 201,
        _ => 200
    };

    public static int ToHttpStatusCode(this ApiResponseErrorCode code) => code switch
    {
        ApiResponseErrorCode.ValidationFailed => 400,
        ApiResponseErrorCode.Unauthorized => 401,
        ApiResponseErrorCode.Forbidden => 403,
        ApiResponseErrorCode.NotFound => 404,
        ApiResponseErrorCode.Conflict => 409,
        // The client has gone; nobody reads this status, but it keeps logs and metrics out of the 5xx bucket.
        ApiResponseErrorCode.RequestCancelled => 499,
        ApiResponseErrorCode.NotImplemented => 501,
        ApiResponseErrorCode.RequestTimedOut => 503,
        ApiResponseErrorCode.DatabaseUnavailable => 503,
        >= ApiResponseErrorCode.NoBayAvailable and < ApiResponseErrorCode.BusinessRuleViolated => 409,
        >= ApiResponseErrorCode.BusinessRuleViolated and < (ApiResponseErrorCode)1500 => 422,
        _ => 500
    };
}
