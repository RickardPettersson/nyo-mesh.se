using System.Text.Json.Serialization;

namespace MeshatNodes;

/// <summary>En sida med resultat från Beacon-API:t.</summary>
internal sealed record Page<T>
{
    [JsonPropertyName("items")] public List<T> Items { get; init; } = [];
    [JsonPropertyName("hasMore")] public bool HasMore { get; init; }
    [JsonPropertyName("nextCursor")] public long? NextCursor { get; init; }
}

/// <summary>En nod enligt GET /api/v1/nodes.</summary>
internal sealed record NodeSummary
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("publicKey")] public string? PublicKey { get; init; }
    [JsonPropertyName("nodeType")] public int NodeType { get; init; }
    [JsonPropertyName("nodeTypeName")] public string? NodeTypeName { get; init; }
    [JsonPropertyName("isObserver")] public bool IsObserver { get; init; }
    [JsonPropertyName("observerId")] public string? ObserverId { get; init; }
    [JsonPropertyName("lat")] public double? Lat { get; init; }
    [JsonPropertyName("lng")] public double? Lng { get; init; }
    [JsonPropertyName("radio")] public string? Radio { get; init; }
    [JsonPropertyName("defaultScope")] public string? DefaultScope { get; init; }
    [JsonPropertyName("iatas")] public List<NodeIata> Iatas { get; init; } = [];
    [JsonPropertyName("neighborIds")] public List<string>? NeighborIds { get; init; }
    [JsonPropertyName("knownNeighborCount")] public int KnownNeighborCount { get; init; }
    [JsonPropertyName("stale")] public bool Stale { get; init; }
    [JsonPropertyName("possiblyForeign")] public bool PossiblyForeign { get; init; }

    /// <summary>Senaste hörning över samtliga IATA-koder noden setts i.</summary>
    [JsonIgnore]
    public DateTimeOffset? LastHeard => Iatas.Count == 0
        ? null
        : DateTimeOffset.FromUnixTimeMilliseconds(Iatas.Max(i => i.LastHeard));

    [JsonPropertyName("lastHeardUtc")]
    public string? LastHeardUtc => LastHeard?.UtcDateTime.ToString("o");
}

internal sealed record NodeIata
{
    [JsonPropertyName("iata")] public string Iata { get; init; } = "";

    /// <summary>Epoch i millisekunder.</summary>
    [JsonPropertyName("lastHeard")] public long LastHeard { get; init; }
}

/// <summary>Felsvar från API:t.</summary>
internal sealed record ApiError
{
    [JsonPropertyName("error")] public string? Error { get; init; }
    [JsonPropertyName("message")] public string? Message { get; init; }
}
