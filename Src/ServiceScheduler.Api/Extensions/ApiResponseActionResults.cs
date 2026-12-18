using Microsoft.AspNetCore.Mvc;
using ModelContracts.Common;

namespace ServiceScheduler.Api.Extensions;

/// <summary>ApiResponse / ServiceResponse → IActionResult (HTTP status + body). Lives in the API because it needs MVC.</summary>
public static class ApiResponseActionResults
{
    /// <summary>
    /// Sends the response with the status that matches its code. For a <c>201</c>, pass <paramref name="location"/> to set the
    /// <c>Location</c> header from the created resource, for example <c>a =&gt; $"/api/appointments/{a.Id}"</c>.
    /// </summary>
    public static IActionResult ToActionResult<T>(this ServiceResponse<T> response, Func<T, string>? location = null)
        => response.ToApiResponse().ToActionResult(location);

    public static IActionResult ToActionResult<T>(this ApiResponse<T> response, Func<T, string>? location = null)
    {
        var status = response.HttpStatusCode;

        if (status == StatusCodes.Status201Created && location is not null)
            return new CreatedResult(location(response.Data), response);

        return new ObjectResult(response) { StatusCode = status };
    }
}
