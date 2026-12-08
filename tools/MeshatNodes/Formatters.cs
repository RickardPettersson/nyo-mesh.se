using System.Globalization;
using System.Text;
using System.Text.Json;

namespace MeshatNodes;

/// <summary>Skriver ut nodlistan i de format kommandoraden erbjuder.</summary>
internal static class Formatters
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Render(IReadOnlyList<NodeSummary> nodes, string prefix, OutputFormat format) =>
        format switch
        {
            OutputFormat.Json => RenderJson(nodes, prefix),
            OutputFormat.Csv => RenderCsv(nodes),
            _ => RenderTable(nodes),
        };

    private static string RenderJson(IReadOnlyList<NodeSummary> nodes, string prefix) =>
        JsonSerializer.Serialize(
            new
            {
                prefix,
                fetchedAtUtc = DateTimeOffset.UtcNow.UtcDateTime.ToString("o"),
                count = nodes.Count,
                nodes,
            },
            JsonOptions);

    private static string RenderCsv(IReadOnlyList<NodeSummary> nodes)
    {
        var sb = new StringBuilder();
        sb.AppendLine("name,nodeType,iatas,lastHeardUtc,lat,lng,knownNeighborCount,stale,isObserver,radio,publicKey,id");

        foreach (var node in nodes)
        {
            sb.AppendLine(string.Join(',', new[]
            {
                Csv(node.Name),
                Csv(node.NodeTypeName ?? node.NodeType.ToString(Inv)),
                Csv(string.Join(' ', node.Iatas.Select(i => i.Iata))),
                Csv(node.LastHeardUtc),
                Csv(node.Lat?.ToString("0.######", Inv)),
                Csv(node.Lng?.ToString("0.######", Inv)),
                Csv(node.KnownNeighborCount.ToString(Inv)),
                Csv(node.Stale ? "true" : "false"),
                Csv(node.IsObserver ? "true" : "false"),
                Csv(node.Radio),
                Csv(node.PublicKey),
                Csv(node.Id),
            }));
        }

        return sb.ToString();
    }

    private static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }

        return value.AsSpan().ContainsAny(',', '"', '\n')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
    }

    private static string RenderTable(IReadOnlyList<NodeSummary> nodes)
    {
        if (nodes.Count == 0)
        {
            return "";
        }

        string[] headers = ["Namn", "Typ", "IATA", "Senast hörd", "Position", "Grannar", "Status"];

        var rows = nodes.Select(node => new[]
        {
            node.Name,
            node.NodeTypeName ?? node.NodeType.ToString(Inv),
            string.Join(',', node.Iatas.Select(i => i.Iata)),
            FormatLastHeard(node.LastHeard),
            node is { Lat: { } lat, Lng: { } lng } ? $"{lat.ToString("0.0000", Inv)}, {lng.ToString("0.0000", Inv)}" : "-",
            node.KnownNeighborCount.ToString(Inv),
            Status(node),
        }).ToList();

        var widths = headers
            .Select((header, column) => rows
                .Select(row => row[column].Length)
                .Append(header.Length)
                .Max())
            .ToArray();

        var sb = new StringBuilder();
        sb.AppendLine(Line(headers, widths));
        sb.AppendLine(Line(widths.Select(w => new string('-', w)).ToArray(), widths));

        foreach (var row in rows)
        {
            sb.AppendLine(Line(row, widths));
        }

        return sb.ToString();
    }

    private static string Line(IReadOnlyList<string> cells, IReadOnlyList<int> widths) =>
        string.Join("  ", cells.Select((cell, i) => cell.PadRight(widths[i]))).TrimEnd();

    private static string FormatLastHeard(DateTimeOffset? lastHeard)
    {
        if (lastHeard is null)
        {
            return "-";
        }

        var local = lastHeard.Value.ToLocalTime();
        var age = DateTimeOffset.Now - lastHeard.Value;
        return $"{local:yyyy-MM-dd HH:mm} ({Age(age)})";
    }

    private static string Age(TimeSpan age) => age switch
    {
        { TotalMinutes: < 1 } => "nu",
        { TotalHours: < 1 } => $"{age.TotalMinutes:F0} min",
        { TotalDays: < 1 } => $"{age.TotalHours:F0} h",
        _ => $"{age.TotalDays:F0} d",
    };

    private static string Status(NodeSummary node)
    {
        var flags = new List<string>();
        if (node.Stale) flags.Add("stale");
        if (node.IsObserver) flags.Add("observer");
        if (node.PossiblyForeign) flags.Add("möjl. utanför");
        return flags.Count == 0 ? "ok" : string.Join(", ", flags);
    }
}
