using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ModelContracts.Common;

/// <summary>
/// Picks the error code for an exception. Shared by <see cref="ApiResponse{T}.SetException(Exception, ApiModule)"/> and
/// <see cref="ServiceResponse{T}.SetException(Exception, ApiModule)"/> so both layers classify failures the same way.
/// </summary>
public static class ExceptionErrorCodeMapper
{
    private const string ExclusionViolation = "23P01";
    private const string UniqueViolation = "23505";
    private const string LockNotAvailable = "55P03";

    public static ApiResponseErrorCode ToErrorCode(Exception ex, ApiModule module = ApiModule.Common)
    {
        var moduleCode = module switch
        {
            ApiModule.Appointment => ApiResponseErrorCode.AppointmentFailed,
            ApiModule.Availability => ApiResponseErrorCode.AvailabilityFailed,
            _ => ApiResponseErrorCode.ExceptionError
        };

        return ex switch
        {
            OperationCanceledException => ApiResponseErrorCode.RequestCancelled,

            PostgresException { SqlState: ExclusionViolation or UniqueViolation } => ApiResponseErrorCode.Conflict,
            PostgresException { SqlState: LockNotAvailable } => ApiResponseErrorCode.SlotContended,
            PostgresException => ApiResponseErrorCode.DatabaseError,
            NpgsqlException => ApiResponseErrorCode.DatabaseUnavailable,

            DbUpdateException { InnerException: { } inner } => ToErrorCode(inner, module) switch
            {
                ApiResponseErrorCode.DatabaseError => ApiResponseErrorCode.DatabaseUpdateFailed,
                var innerCode => innerCode
            },
            DbUpdateException => ApiResponseErrorCode.DatabaseUpdateFailed,

            InvalidOperationException { InnerException: NpgsqlException } => ApiResponseErrorCode.DatabaseUnavailable,
            InvalidOperationException { Message: "The ConnectionString property has not been initialized." }
                => ApiResponseErrorCode.DatabaseUnavailable,

            _ => moduleCode
        };
    }
}
