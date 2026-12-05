using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Server;

namespace Assistant.Api.Tools;

[McpServerToolType]
public static class DateTools
{
    [McpServerTool, Description("Gets the current date and time in UTC in ISO 8601 format.")]
    public static string GetCurrentDate()
        => DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
}
