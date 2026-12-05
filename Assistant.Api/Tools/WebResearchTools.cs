using System.ComponentModel;

using Assistant.Api.Services;

using ModelContextProtocol.Server;

namespace Assistant.Api.Tools;

/// <summary>Web search and page inspection tools exposed through MCP.</summary>
[McpServerToolType]
public static class WebResearchTools
{
    /// <summary>Searches the web and returns titles, snippets, and source URLs.</summary>
    /// <param name="query">A concise web search query.</param>
    /// <param name="maxResults">The requested result count, capped by server configuration.</param>
    /// <param name="searchService">The SearXNG search service resolved from dependency injection.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    [McpServerTool, Description(
        "Searches the public web through the local SearXNG instance. Returns a small JSON list of titles, snippets, URLs, and search engines. Use this for broad web searches.")]
    public static Task<string> SearchWeb(
        [Description("What to search for on the web.")] string query,
        SearxngSearchService searchService,
        [Description("Number of results to return, from 1 to the configured maximum.")] int maxResults = 3,
        CancellationToken cancellationToken = default)
        => searchService.SearchAsync(query, maxResults, cancellationToken);

    /// <summary>Fetches and extracts text from one public web page.</summary>
    /// <param name="url">The absolute URL of the page to inspect.</param>
    /// <param name="pageInspectionService">The page reader resolved from dependency injection.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    [McpServerTool, Description(
        "Inspects one specific public HTTP or HTTPS web page and returns its title and bounded readable text. Use this after a search when you need details from a result. Private or local network addresses are not allowed.")]
    public static Task<string> InspectPage(
        [Description("The absolute URL of the web page to read.")] string url,
        PageInspectionService pageInspectionService,
        CancellationToken cancellationToken)
        => pageInspectionService.InspectAsync(url, cancellationToken);
}