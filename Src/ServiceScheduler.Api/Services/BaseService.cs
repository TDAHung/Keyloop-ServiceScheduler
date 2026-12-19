using ModelContracts.Common;

namespace ServiceScheduler.Api.Services;

/// <summary>What every service shares. A service returns <see cref="ServiceResponse{T}"/> for expected outcomes with
/// <c>SetSuccess</c> and <c>SetError</c>, and hands anything unexpected to <see cref="HandleException{T}"/>.</summary>
public abstract class BaseService(ILogger logger)
{
    protected readonly ILogger _logger = logger;

    /// <summary>Turns an unexpected exception into a failed response. The exception goes to the log; the client gets
    /// the error code only, never the exception text. A cancelled request is not an error, so it is logged as
    /// information.</summary>
    /// <param name="exception">The exception that was caught.</param>
    /// <param name="module">The part of the API that failed; it decides the fallback error code.</param>
    /// <param name="operation">What the service was doing, for the log: <c>Booking an appointment</c>.</param>
    protected ServiceResponse<T> HandleException<T>(Exception exception, ApiModule module, string operation)
    {
        var code = ExceptionErrorCodeMapper.ToErrorCode(exception, module);

        if (code == ApiResponseErrorCode.RequestCancelled)
            _logger.LogInformation("{Operation}: the request was cancelled", operation);
        else
            _logger.LogError(exception, "{Operation} failed with code {Code}", operation, code);

        return ServiceResponse<T>.SetError(code, exception: exception);
    }
}
