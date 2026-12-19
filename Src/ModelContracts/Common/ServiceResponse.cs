using System.Collections;

namespace ModelContracts.Common;

/// <summary>
/// The Result pattern: every service method returns a <see cref="ServiceResponse{T}"/> instead of throwing for expected
/// outcomes (validation, not found, booking conflict, business rule). Exceptions are kept for the unexpected. This is the
/// one place that decides the result code, the message and the HTTP status. The controller sends
/// <see cref="ToApiResponse"/> as the body and <see cref="HttpStatusCode"/> as the status.
/// </summary>
public sealed class ServiceResponse<T>
{
    private ServiceResponse() { }

    public bool Success { get; private init; }

    /// <summary>The result. Only meaningful when <see cref="Success"/> is true.</summary>
    public T Data { get; private init; } = default!;

    public ApiResponseSuccessCode SuccessCode { get; private init; }

    public ApiResponseErrorCode ErrorCode { get; private init; } = ApiResponseErrorCode.UnknownError;

    /// <summary>Optional message that replaces the code's description on success.</summary>
    public string? Message { get; private init; }

    /// <summary>Extra detail for a failure, for example which field failed validation.</summary>
    public string DetailMessage { get; private init; } = string.Empty;

    /// <summary>Kept for logging on the server. It is not copied into the response body.</summary>
    public Exception? Exception { get; private init; }

    /// <summary>The HTTP status this result is sent with, taken from its code.</summary>
    public int HttpStatusCode => Success ? SuccessCode.ToHttpStatusCode() : ErrorCode.ToHttpStatusCode();

    public static ServiceResponse<T> SetSuccess(
        T data, ApiResponseSuccessCode code = ApiResponseSuccessCode.Success, string? message = null)
        => new() { Success = true, Data = data, SuccessCode = code, Message = message };

    public static ServiceResponse<T> SetError(
        ApiResponseErrorCode code, string detailMessage = "", Exception? exception = null)
        => new() { Success = false, ErrorCode = code, DetailMessage = detailMessage, Exception = exception };

    /// <summary>A failure whose code is chosen from the exception, with the exception's message as the detail.</summary>
    public static ServiceResponse<T> SetException(Exception ex, ApiModule module = ApiModule.Common)
        => SetError(ExceptionErrorCodeMapper.ToErrorCode(ex, module), ex.Message, ex);

    /// <summary>Lets a service write <c>return appointment;</c> for the plain success case.</summary>
    public static implicit operator ServiceResponse<T>(T data) => SetSuccess(data);

    /// <summary>Lets a service write <c>return ApiResponseErrorCode.NoBayAvailable;</c>.</summary>
    public static implicit operator ServiceResponse<T>(ApiResponseErrorCode code) => SetError(code);

    /// <summary>Transforms the data of a success (for example entity → DTO); a failure passes through unchanged.</summary>
    public ServiceResponse<TOut> Map<TOut>(Func<T, TOut> map)
        => Success
            ? ServiceResponse<TOut>.SetSuccess(map(Data), SuccessCode, Message)
            : ServiceResponse<TOut>.SetError(ErrorCode, DetailMessage, Exception);

    /// <summary>Runs the next step only if this one succeeded.</summary>
    public async Task<ServiceResponse<TOut>> BindAsync<TOut>(Func<T, Task<ServiceResponse<TOut>>> next)
        => Success ? await next(Data) : ServiceResponse<TOut>.SetError(ErrorCode, DetailMessage, Exception);

    /// <summary>The response body for this result. The message is the code's description unless the service gave its
    /// own. A plain success that carries an empty list is reported as <see cref="ApiResponseSuccessCode.SuccessNoRecords"/>.</summary>
    public ApiResponse<T> ToApiResponse()
    {
        if (!Success)
        {
            return new ApiResponse<T>
            {
                Success = false,
                Code = (int)ErrorCode,
                Message = ErrorCode.GetDescription(),
                DetailMessage = DetailMessage
            };
        }

        var code = SuccessCode;
        var description = code.GetDescription();

        if (code.HasEmptyResponse() && IsEmptyCollection(Data))
            (code, description) = code.GetEmptyResponseInfo();

        return new ApiResponse<T>
        {
            Success = true,
            Code = (int)code,
            Message = Message ?? description,
            Data = Data
        };
    }

    private static bool IsEmptyCollection(T data)
        => data switch
        {
            null => true,
            string => false,
            ICollection collection => collection.Count == 0,
            _ => false
        };
}
