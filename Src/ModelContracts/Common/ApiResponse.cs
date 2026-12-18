using System.Collections;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace ModelContracts.Common;

/// <summary>
/// Standard envelope returned by every REST endpoint. Build one with <see cref="SetSuccess(T, ApiResponseSuccessCode)"/>,
/// <see cref="SetError"/> or <see cref="SetException(Exception, ApiModule)"/> rather than by hand, so the code and message
/// stay in step. Controllers normally get one from a <see cref="ServiceResponse{T}"/> through
/// <see cref="ServiceResponseMappings.ToApiResponse{T}"/>. The trace ID is not part of the body: it is sent in the
/// <c>X-Trace-Id</c> response header.
/// </summary>
public class ApiResponse<T>
{
    public string Message { get; set; } = string.Empty;

    public string DetailMessage { get; set; } = string.Empty;

    public bool Success { get; set; }

    public int Code { get; set; } = (int)ApiResponseErrorCode.UnknownError;

    public T Data { get; set; } = default!;

    /// <summary>Kept for logging on the server; never serialised to the client.</summary>
    [JsonIgnore]
    public Exception? Exception { get; set; }

    /// <summary>The HTTP status this response is sent with. Derived from <see cref="Code"/>; not serialised.</summary>
    [JsonIgnore]
    public int HttpStatusCode => Success
        ? ((ApiResponseSuccessCode)Code).ToHttpStatusCode()
        : ((ApiResponseErrorCode)Code).ToHttpStatusCode();

    public static ApiResponse<T> SetSuccess(T data, ApiResponseSuccessCode code = ApiResponseSuccessCode.Success)
    {
        var message = code.GetDescription();
        var responseCode = code;

        if (IsEmptyCollection(data) && code.HasEmptyResponse())
        {
            (responseCode, message) = code.GetEmptyResponseInfo();
        }

        return new ApiResponse<T>
        {
            Success = true,
            Data = data,
            Code = (int)responseCode,
            Message = message
        };
    }

    /// <summary>A success that carries the service's own message rather than the code's description.</summary>
    public static ApiResponse<T> SetSuccess(T data, ApiResponseSuccessCode code, string message)
    {
        var response = SetSuccess(data, code);
        response.Message = message;
        return response;
    }

    private static bool IsEmptyCollection(T data)
    {
        if (data is null)
            return true;

        if (data is string)
            return false;

        if (data is Array array)
            return array.Length == 0;

        if (data is ICollection collection)
            return collection.Count == 0;

        return false;
    }

    public static ApiResponse<T> SetError(
        ApiResponseErrorCode code, string detailMessage = "", Exception? exception = null)
        => new()
        {
            Success = false,
            Data = default!,
            Code = (int)code,
            Message = code.GetDescription(),
            DetailMessage = detailMessage,
            Exception = exception
        };

    /// <summary>
    /// Logs the exception, then builds the error response. Do not pass an <paramref name="input"/> that contains personal
    /// data (names, emails, phone numbers, VINs): it is written to the log as is.
    /// </summary>
    public static ApiResponse<T> SetException(
        Exception ex,
        ILogger? logger,
        ApiModule module = ApiModule.Common,
        object? input = null,
        string endpoint = "")
    {
        logger?.LogError(ex, "{Module} failure at {Endpoint}. Input: {@Input}", module, endpoint, input);

        return SetException(ex, module);
    }

    public static ApiResponse<T> SetException(Exception ex, ApiModule module = ApiModule.Common)
        => SetError(ExceptionErrorCodeMapper.ToErrorCode(ex, module), ex.Message, ex);
}
