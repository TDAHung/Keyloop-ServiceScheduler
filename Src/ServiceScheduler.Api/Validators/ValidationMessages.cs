using FluentValidation.Results;

namespace ServiceScheduler.Api.Validators;

public static class ValidationMessages
{
    public const string Required = "{PropertyName} is required.";

    /// <summary>One line for <c>DetailMessage</c>, naming each field: <c>StartTime: StartTime is required.</c></summary>
    public static string ToDetailMessage(this ValidationResult result)
        => string.Join(" ", result.Errors.Select(error => $"{error.PropertyName}: {error.ErrorMessage}"));
}
