using Assistant.Api.Options;

namespace Assistant.Api.Extensions;

internal static class AssistantOptionsServiceCollectionExtensions
{
    internal static IServiceCollection AddAssistantOptions(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<LlmOptions>()
            .Bind(configuration.GetSection(LlmOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => Uri.TryCreate(options.Endpoint, UriKind.Absolute, out var endpoint)
                    && (endpoint.Scheme == Uri.UriSchemeHttp
                        || endpoint.Scheme == Uri.UriSchemeHttps),
                "Llm:Endpoint must be an absolute HTTP or HTTPS URL.")
            .ValidateOnStart();

        services.AddOptions<McpOptions>()
            .Bind(configuration.GetSection(McpOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => Uri.TryCreate(options.Endpoint, UriKind.Absolute, out var endpoint)
                    && (endpoint.Scheme == Uri.UriSchemeHttp
                        || endpoint.Scheme == Uri.UriSchemeHttps),
                "Mcp:Endpoint must be an absolute HTTP or HTTPS URL.")
            .ValidateOnStart();

        services.AddOptions<WebResearchOptions>()
            .Bind(configuration.GetSection(WebResearchOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => Uri.TryCreate(
                        options.SearxngBaseUrl,
                        UriKind.Absolute,
                        out var endpoint)
                    && (endpoint.Scheme == Uri.UriSchemeHttp
                        || endpoint.Scheme == Uri.UriSchemeHttps)
                    && string.IsNullOrWhiteSpace(endpoint.UserInfo),
                "WebResearch:SearxngBaseUrl must be an absolute HTTP or HTTPS URL without user information.")
            .ValidateOnStart();

        services.AddOptions<WahaOptions>()
            .Bind(configuration.GetSection(WahaOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => Uri.TryCreate(
                        options.BaseUrl,
                        UriKind.Absolute,
                        out var endpoint)
                    && (endpoint.Scheme == Uri.UriSchemeHttp
                        || endpoint.Scheme == Uri.UriSchemeHttps)
                    && string.IsNullOrWhiteSpace(endpoint.UserInfo)
                    && string.IsNullOrWhiteSpace(endpoint.Query)
                    && string.IsNullOrWhiteSpace(endpoint.Fragment),
                "Waha:BaseUrl must be an absolute HTTP or HTTPS URL without user information, query, or fragment.")
            .Validate(
                options => options.ApiKey is null
                    || !options.ApiKey.Any(char.IsControl),
                "Waha:ApiKey cannot contain control characters.")
            .Validate(
                options => options.WebhookSecret is null
                    || !options.WebhookSecret.Any(char.IsControl),
                "Waha:WebhookSecret cannot contain control characters.")
            .ValidateOnStart();

        return services;
    }
}
