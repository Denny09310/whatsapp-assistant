using Microsoft.AspNetCore.Diagnostics.HealthChecks;

using Scalar.AspNetCore;

namespace Assistant.Api.Extensions;

internal static class AssistantEndpointRouteBuilderExtensions
{
    internal static WebApplication MapAssistantEndpoints(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false
        });
        app.MapHealthChecks("/health/ready", CreateReadinessHealthCheckOptions());
        app.MapHealthChecks("/health", CreateReadinessHealthCheckOptions());

        app.MapWahaWebhookEndpoints();

        app.MapMcp("/mcp");

        return app;
    }

    private static HealthCheckOptions CreateReadinessHealthCheckOptions()
        => new()
        {
            Predicate = healthCheck => healthCheck.Tags.Contains("ready")
        };
}