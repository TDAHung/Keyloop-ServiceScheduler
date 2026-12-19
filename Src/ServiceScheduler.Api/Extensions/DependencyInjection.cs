using Microsoft.OpenApi;

namespace ServiceScheduler.Api.Extensions;

public static class DependencyInjection
{

    public static IServiceCollection AddExtensions(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOpenApi(options => options.AddSchemaTransformer((schema, context, _) =>
        {
            // Times are written by a custom JSON converter, so the generator has to be told what they look like.
            if (context.JsonTypeInfo.Type == typeof(DateTimeOffset))
            {
                schema.Type = JsonSchemaType.String;
                schema.Format = "date-time";
            }

            return Task.CompletedTask;
        }));

        return services;
    }
}
