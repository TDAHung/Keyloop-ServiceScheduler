using ServiceScheduler.Api.Data;
using ServiceScheduler.Api.Extensions;
using ServiceScheduler.Api.Middlewares;
using ServiceScheduler.Api.Repositories;
using ServiceScheduler.Api.Settings;

namespace ServiceScheduler.Api;

static class Program
{
    static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddDatabase(builder.Configuration);

        builder.Services.AddConfigurations(builder.Configuration);

        builder.Services.AddRepositories();

        builder.Services.AddServices(builder.Configuration);

        builder.Services.AddControllers();

        var app = builder.Build();

        // Middlewares
        app.UseTraceIdResponseHeaderMiddleware();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Local"))
        {
            app.MapOpenApi();
            app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Service Scheduler API"));
        }

        app.UseHttpsRedirection();

        app.MapControllers();

        app.Run();
    }
}
