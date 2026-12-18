using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ModelContracts.Common;
using ServiceScheduler.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .ConfigureApiBehaviorOptions(o =>
    {
        o.InvalidModelStateResponseFactory = context =>
        {
            var details = context.ModelState
                .Where(e => e.Value is { Errors.Count: > 0 })
                .Select(e => $"{e.Key}: {string.Join(" ", e.Value!.Errors.Select(x => x.ErrorMessage))}");

            return ApiResponse<object?>
                .SetError(ApiResponseErrorCode.ValidationFailed, string.Join("; ", details))
                .ToActionResult();
        };
    });

builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error ?? new Exception("Unknown error");
    var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();

    var response = ApiResponse<object?>.SetException(exception, logger, endpoint: context.Request.Path);
    if (!app.Environment.IsDevelopment())
        response.DetailMessage = string.Empty;

    context.Response.StatusCode = response.HttpStatusCode;
    await context.Response.WriteAsJsonAsync(response, context.RequestServices
        .GetRequiredService<Microsoft.Extensions.Options.IOptions<JsonOptions>>().Value.JsonSerializerOptions);
}));

app.Use((context, next) =>
{
    var traceId = Activity.Current?.TraceId.ToString() ?? ActivityTraceId.CreateRandom().ToString();
    context.Response.OnStarting(() =>
    {
        context.Response.Headers["X-Trace-Id"] = traceId;
        return Task.CompletedTask;
    });
    return next(context);
});

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program;
