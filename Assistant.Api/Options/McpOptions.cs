using System.ComponentModel.DataAnnotations;

namespace Assistant.Api.Options;

/// <summary>Configuration for the assistant's MCP server connection.</summary>
public sealed class McpOptions
{
    /// <summary>The configuration section containing these settings.</summary>
    public const string SectionName = "Mcp";

    /// <summary>The absolute HTTP or HTTPS URL of the MCP endpoint.</summary>
    [Required]
    public string Endpoint { get; set; } = "http://localhost:8080/mcp";
}
