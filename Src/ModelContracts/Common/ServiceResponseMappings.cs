namespace ModelContracts.Common;

/// <summary>ServiceResponse (service layer) → ApiResponse (HTTP body). The HTTP status comes from the code.</summary>
public static class ServiceResponseMappings
{
    public static ApiResponse<T> ToApiResponse<T>(this ServiceResponse<T> response)
    {
        if (!response.Success)
            return ApiResponse<T>.SetError(response.ErrorCode, response.DetailMessage, response.Exception);

        return response.Message is null
            ? ApiResponse<T>.SetSuccess(response.Data, response.SuccessCode)
            : ApiResponse<T>.SetSuccess(response.Data, response.SuccessCode, response.Message);
    }
}
