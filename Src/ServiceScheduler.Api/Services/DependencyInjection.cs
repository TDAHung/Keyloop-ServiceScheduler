using FluentValidation;
using ServiceScheduler.Api.Helpers;
using ServiceScheduler.Api.Services.Interfaces;
using ServiceScheduler.Api.Validators;

namespace ServiceScheduler.Api.Services;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        // Validation messages name the field exactly as the API contract does ("StartTime", not "Start Time").
        ValidatorOptions.Global.DisplayNameResolver = (_, member, _) => member?.Name;

        services.AddValidatorsFromAssemblyContaining<CreateAppointmentRequestValidator>();

        // The clock is injected so the booking rules can be tested at any point in time.
        services.AddSingleton(TimeProvider.System);

        services.AddScoped<IAppointmentService, AppointmentService>();
        services.AddScoped<IAvailabilityService, AvailabilityService>();

        return services;
    }
}
