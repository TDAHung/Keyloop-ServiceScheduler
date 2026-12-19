using ServiceScheduler.Api.Middlewares;

namespace ServiceScheduler.Api;

static class Program
{
    static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddControllers();

        builder.Services.AddOpenApi();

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
