
namespace ModelContracts.Common;

/// <summary>
/// The Result pattern for the service layer: every service method returns a <see cref="ServiceResponse{T}"/> instead of
/// throwing for expected outcomes (validation, not found, booking conflict, business rule). Exceptions are kept for the
/// unexpected. The service knows nothing about HTTP; the controller calls <c>ToApiResponse()</c> and returns the resulting
/// <see cref="ApiResponse{T}"/> directly, with its <see cref="ApiResponse{T}.HttpStatusCode"/> as the response status.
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

    public Exception? Exception { get; private init; }

    public static ServiceResponse<T> SetSuccess(
        T data, ApiResponseSuccessCode code = ApiResponseSuccessCode.Success, string? message = null)
        => new() { Success = true, Data = data, SuccessCode = code, Message = message };

    public static ServiceResponse<T> SetError(
        ApiResponseErrorCode code, string detailMessage = "", Exception? exception = null)
        => new() { Success = false, ErrorCode = code, DetailMessage = detailMessage, Exception = exception };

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
}
