namespace ModelContracts.Common;

/// <summary>
/// The JSON body of every response, success or error. It only carries the result to the client and has no behaviour
/// of its own: a <see cref="ServiceResponse{T}"/> decides the outcome and produces this body with
/// <see cref="ServiceResponse{T}.ToApiResponse"/>. The trace ID is not part of the body; it is sent in the
/// <c>X-Trace-Id</c> response header.
/// </summary>
public sealed class ApiResponse<T>
{
    /// <summary>Human-readable description of <see cref="Code"/>.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Extra detail for an error, for example which field failed validation. Empty on success.</summary>
    public string DetailMessage { get; init; } = string.Empty;

    public bool Success { get; init; }

    /// <summary>An <see cref="ApiResponseSuccessCode"/> or an <see cref="ApiResponseErrorCode"/>, as a number.</summary>
    public int Code { get; init; } = (int)ApiResponseErrorCode.UnknownError;

    /// <summary>The result on success; <c>null</c> on error.</summary>
    public T Data { get; init; } = default!;
}
