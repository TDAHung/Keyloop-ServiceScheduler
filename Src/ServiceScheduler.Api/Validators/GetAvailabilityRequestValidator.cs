using FluentValidation;
using ModelContracts.DTOs.Availability;

namespace ServiceScheduler.Api.Validators;

public class GetAvailabilityRequestValidator : AbstractValidator<GetAvailabilityRequest>
{
    public GetAvailabilityRequestValidator()
    {
        RuleFor(r => r.DealershipId).NotEmpty().WithMessage(ValidationMessages.Required);
        RuleFor(r => r.ServiceTypeId).NotEmpty().WithMessage(ValidationMessages.Required);
        RuleFor(r => r.Date).NotNull().WithMessage(ValidationMessages.Required);
    }
}
