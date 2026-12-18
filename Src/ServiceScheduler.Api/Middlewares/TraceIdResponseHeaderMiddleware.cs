using System.Diagnostics;

namespace ServiceScheduler.Api.Middlewares;

public class TraceIdResponseHeaderMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Trace-Id";

    public Task InvokeAsync(HttpContext context)
    {
        var traceId = Activity.Current?.TraceId.ToHexString();
        if (traceId is not null)
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers[HeaderName] = traceId;
                return Task.CompletedTask;
            });
        }
        return next(context);
    }
}

public static class RequestTraceIdMiddleware
{
    public static IApplicationBuilder UseTraceIdResponseHeaderMiddleware(this IApplicationBuilder app) =>
        app.UseMiddleware<TraceIdResponseHeaderMiddleware>();
}
