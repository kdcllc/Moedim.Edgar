using System.ComponentModel;
using ModelContextProtocol.Server;

namespace Moedim.Mcp.Template.Tools;

internal sealed class TemplateTools
{
    [McpServerTool]
    [Description("Returns a friendly greeting.")]
    public string Hello(
        [Description("Name to greet. Defaults to 'world'.")] string name = "world")
    {
        var target = string.IsNullOrWhiteSpace(name) ? "world" : name.Trim();
        return $"Hello, {target}!";
    }

    [McpServerTool]
    [Description("Returns the current UTC timestamp in ISO-8601 format.")]
    public string UtcNow()
    {
        return DateTime.UtcNow.ToString("O");
    }

    [McpServerTool(UseStructuredContent = true)]
    [Description("Returns the server time as a typed result with a JSON output schema.")]
    public ServerTimeResult GetServerTime()
    {
        var now = TimeProvider.System.GetUtcNow();
        return new ServerTimeResult(now, TimeProvider.System.LocalTimeZone.Id, now.ToUnixTimeSeconds());
    }
}

/// <summary>Typed result of <c>GetServerTime</c>.</summary>
/// <param name="UtcNow">Current UTC time.</param>
/// <param name="TimeZone">Server local time zone id.</param>
/// <param name="UnixTimeSeconds">Current Unix time in seconds.</param>
public sealed record ServerTimeResult(DateTimeOffset UtcNow, string TimeZone, long UnixTimeSeconds);
