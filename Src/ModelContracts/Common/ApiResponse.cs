namespace ModelContracts.Common;

/// <summary>
/// The JSON body of every response, success or error. The trace ID is not part of the body; it is sent in the
/// <c>X-Trace-Id</c> response header.
/// </summary>
/// <remarks>It only carries the result to the client and has no behaviour of its own: a
/// <see cref="ServiceResponse{T}"/> decides the outcome and produces this body with
/// <see cref="ServiceResponse{T}.ToApiResponse"/>.</remarks>
public sealed class ApiResponse<T>
{
    /// <summary>Human-readable description of <c>Code</c>.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Extra detail for an error, for example which field failed validation. Empty on success.</summary>
    public string DetailMessage { get; init; } = string.Empty;

    /// <summary><c>true</c> when the request succeeded, <c>false</c> on any error.</summary>
    public bool Success { get; init; }

    /// <summary>What happened, as a number: 0 to 5 for a success, 1000 and above for an error. The possible values
    /// are listed with each endpoint.</summary>
    public int Code { get; init; } = (int)ApiResponseErrorCode.UnknownError;

    /// <summary>The result on success; <c>null</c> on error.</summary>
    public T Data { get; init; } = default!;
}
