using System.Net;
using System.Text.Json;

using Assistant.Api.Options;

using Microsoft.Extensions.Options;

namespace Assistant.Api.Services;

/// <summary>Searches the web through the configured local SearXNG instance.</summary>
public sealed class SearxngSearchService(
    HttpClient httpClient,
    IOptions<WebResearchOptions> options)
{
    private readonly WebResearchOptions _options = options.Value;

    /// <summary>Returns a bounded set of web search results as JSON.</summary>
    /// <param name="query">The search query.</param>
    /// <param name="maxResults">The requested number of results.</param>
    /// <param name="cancellationToken">Cancels the search request.</param>
    public async Task<string> SearchAsync(
        string query,
        int maxResults,
        CancellationToken cancellationToken)
    {
        query = query?.Trim() ?? string.Empty;
        if (query.Length == 0)
        {
            throw new ArgumentException("A search query is required.", nameof(query));
        }

        if (query.Length > _options.MaxQueryLength)
        {
            throw new ArgumentException(
                $"The search query must be {_options.MaxQueryLength} characters or fewer.",
                nameof(query));
        }

        var resultLimit = Math.Clamp(maxResults, 1, _options.MaxSearchResults);
        var requestUri = new Uri(
            httpClient.BaseAddress!,
            $"search?q={Uri.EscapeDataString(query)}&format=json");

        using var response = await httpClient.GetAsync(
            requestUri,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            throw new InvalidOperationException(
                "SearXNG rejected JSON output. Enable the json format in its search settings.");
        }

        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(
            stream,
            cancellationToken: cancellationToken);

        var results = new List<object>();
        if (document.RootElement.TryGetProperty("results", out var items)
            && items.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in items.EnumerateArray().Take(resultLimit))
            {
                var url = GetString(item, "url");
                if (!Uri.TryCreate(url, UriKind.Absolute, out var resultUri)
                    || (resultUri.Scheme != Uri.UriSchemeHttp
                        && resultUri.Scheme != Uri.UriSchemeHttps))
                {
                    continue;
                }

                results.Add(new
                {
                    title = Truncate(GetString(item, "title"), 300),
                    url = resultUri.AbsoluteUri,
                    snippet = Truncate(
                        GetString(item, "content"),
                        _options.MaxSnippetCharacters),
                    engine = Truncate(GetString(item, "engine"), 80)
                });
            }
        }

        return JsonSerializer.Serialize(new { query, results });
    }

    private static string GetString(JsonElement element, string propertyName)
        => element.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? string.Empty
                : string.Empty;

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];
}