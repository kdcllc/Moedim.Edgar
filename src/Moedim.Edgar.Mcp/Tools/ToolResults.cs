using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace Moedim.Edgar.Mcp.Tools;

/// <summary>
/// Builds tool results carrying both the 2.2 text block and typed structured content.
/// </summary>
internal static class ToolResults
{
    /// <summary>The options the tools used before structured output: PascalCase, indented.</summary>
    public static readonly JsonSerializerOptions TextOptions = new()
    {
        WriteIndented = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver()
    };

    /// <summary>Text block is the indented JSON of <paramref name="value"/>; structured content is its camelCase form.</summary>
    public static CallToolResult Json<T>(T value) =>
        Text(JsonSerializer.Serialize(value, TextOptions), value);

    /// <summary>Text block is the indented JSON of <paramref name="textValue"/>; structured content is <paramref name="structured"/>.</summary>
    public static CallToolResult Json<TText, TStructured>(TText textValue, TStructured structured) =>
        Text(JsonSerializer.Serialize(textValue, TextOptions), structured);

    /// <summary>Text block is <paramref name="text"/> verbatim; structured content is <paramref name="value"/>.</summary>
    public static CallToolResult Text<T>(string text, T value) => new()
    {
        Content = [new TextContentBlock { Text = text }],
        StructuredContent = JsonSerializer.SerializeToElement(value, McpJsonUtilities.DefaultOptions)
    };
}
