using FluentValidation;
using ModelContracts.DTOs.Appointments;

namespace ServiceScheduler.Api.Validators;

/// <summary>Checks that every field was sent. The format of each value (a GUID, a time with an offset) is checked
/// earlier, when the request body is read.</summary>
public class CreateAppointmentRequestValidator : AbstractValidator<CreateAppointmentRequest>
{
    public CreateAppointmentRequestValidator()
    {
        RuleFor(r => r.DealershipId).NotEmpty().WithMessage(ValidationMessages.Required);
        RuleFor(r => r.CustomerId).NotEmpty().WithMessage(ValidationMessages.Required);
        RuleFor(r => r.VehicleId).NotEmpty().WithMessage(ValidationMessages.Required);
        RuleFor(r => r.ServiceTypeId).NotEmpty().WithMessage(ValidationMessages.Required);
        RuleFor(r => r.StartTime).NotEmpty().WithMessage(ValidationMessages.Required);
    }
}
