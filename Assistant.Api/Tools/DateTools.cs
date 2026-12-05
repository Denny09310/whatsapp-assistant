using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Server;

namespace Assistant.Api.Tools;

/// <summary>MCP tools for date and time information.</summary>
[McpServerToolType]
public static class DateTools
{
    /// <summary>Gets the current date and time in UTC.</summary>
    [McpServerTool, Description("Gets the current date and time in UTC in ISO 8601 format.")]
    public static string GetCurrentDate()
        => DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
}
