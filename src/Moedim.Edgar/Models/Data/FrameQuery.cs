using System.Text.Json.Serialization;

namespace Moedim.Edgar.Models.Data;

/// <summary>
/// The SEC Frames API response: one fact per filer for a calendar period.
/// </summary>
public sealed class FrameQuery
{
    private FrameDataPoint[] _data = [];

    /// <summary>
    /// XBRL taxonomy.
    /// </summary>
    [JsonPropertyName("taxonomy")]
    public string Taxonomy { get; set; } = string.Empty;

    /// <summary>
    /// XBRL tag.
    /// </summary>
    [JsonPropertyName("tag")]
    public string Tag { get; set; } = string.Empty;

    /// <summary>
    /// Calendar period code (e.g., CY2019Q1I).
    /// </summary>
    [JsonPropertyName("ccp")]
    public string Ccp { get; set; } = string.Empty;

    /// <summary>
    /// Unit of measure.
    /// </summary>
    [JsonPropertyName("uom")]
    public string Uom { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable label.
    /// </summary>
    [JsonPropertyName("label")]
    public string? Label { get; set; }

    /// <summary>
    /// Description of the concept.
    /// </summary>
    [JsonPropertyName("description")]
    public string? Description { get; set; }

    /// <summary>
    /// Number of data points reported by SEC.
    /// </summary>
    [JsonPropertyName("pts")]
    public int Pts { get; set; }

    /// <summary>
    /// Data points, one per filer.
    /// </summary>
    [JsonPropertyName("data")]
    public FrameDataPoint[] Data
    {
        get => _data;
        set => _data = value ?? [];
    }
}

/// <summary>
/// One filer's value within a frame.
/// </summary>
public sealed class FrameDataPoint
{
    /// <summary>
    /// Accession number of the source filing.
    /// </summary>
    [JsonPropertyName("accn")]
    public string Accn { get; set; } = string.Empty;

    /// <summary>
    /// Central Index Key of the filer.
    /// </summary>
    [JsonPropertyName("cik")]
    public long Cik { get; set; }

    /// <summary>
    /// Entity name.
    /// </summary>
    [JsonPropertyName("entityName")]
    public string EntityName { get; set; } = string.Empty;

    /// <summary>
    /// Business location code.
    /// </summary>
    [JsonPropertyName("loc")]
    public string? Loc { get; set; }

    /// <summary>
    /// Start of the period; null for instantaneous facts.
    /// </summary>
    [JsonPropertyName("start")]
    public DateTime? Start { get; set; }

    /// <summary>
    /// End of the period.
    /// </summary>
    [JsonPropertyName("end")]
    public DateTime End { get; set; }

    /// <summary>
    /// Reported value.
    /// </summary>
    [JsonPropertyName("val")]
    public decimal Val { get; set; }
}
