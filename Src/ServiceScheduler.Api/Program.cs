using Serilog;
using ServiceScheduler.Api.Controllers;
using ServiceScheduler.Api.Data;
using ServiceScheduler.Api.Data.Seeders;
using ServiceScheduler.Api.Extensions;
using ServiceScheduler.Api.Middlewares;
using ServiceScheduler.Api.Repositories;
using ServiceScheduler.Api.Services;
using ServiceScheduler.Api.Settings;

namespace ServiceScheduler.Api;

static class Program
{
    static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddDatabase(builder.Configuration);

        builder.Services.AddSettings(builder.Configuration);

        builder.Services.AddExtensions(builder.Configuration);

        builder.Services.AddRepositories();

        builder.Services.AddApplicationServices();

        builder.Services.AddApiControllers();

        var app = builder.Build();

        await app.InitializeDatabaseAsync();

        // Middlewares
        app.UseTraceIdResponseHeaderMiddleware();

        // One log line per request: method, path, status and duration.
        app.UseSerilogRequestLogging();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Local"))
        {
            app.MapOpenApi();
            app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Service Scheduler API"));
        }

        app.UseHttpsRedirection();

        app.MapControllers();

        await app.RunAsync();
    }
}
