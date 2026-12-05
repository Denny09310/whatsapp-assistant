using System.ComponentModel.DataAnnotations;

namespace Assistant.Api.Options;

/// <summary>Limits and local endpoint settings for web research tools.</summary>
public sealed class WebResearchOptions
{
    /// <summary>The configuration section containing these settings.</summary>
    public const string SectionName = "WebResearch";

    /// <summary>The base URL for the local SearXNG instance.</summary>
    [Required]
    public string SearxngBaseUrl { get; set; } = "http://searxng:8080";

    /// <summary>The maximum number of results returned by one search.</summary>
    [Range(1, 10)]
    public int MaxSearchResults { get; set; } = 3;

    /// <summary>The maximum number of characters returned for each search snippet.</summary>
    [Range(100, 1000)]
    public int MaxSnippetCharacters { get; set; } = 300;

    /// <summary>The maximum number of characters accepted in a search query.</summary>
    [Range(50, 2000)]
    public int MaxQueryLength { get; set; } = 500;

    /// <summary>The maximum downloaded page size, in bytes.</summary>
    [Range(1024, 4194304)]
    public int MaxPageBytes { get; set; } = 1048576;

    /// <summary>The maximum extracted page text returned to the model.</summary>
    [Range(500, 50000)]
    public int MaxPageCharacters { get; set; } = 3500;

    /// <summary>The timeout, in seconds, for each web request.</summary>
    [Range(1, 60)]
    public int RequestTimeoutSeconds { get; set; } = 15;

    /// <summary>The maximum number of page redirects to follow.</summary>
    [Range(0, 5)]
    public int MaxRedirects { get; set; } = 3;
}
