namespace MeshatNodes;

internal enum OutputFormat { Table, Json, Csv }

/// <summary>Inställningar från kommandoraden.</summary>
internal sealed class CliOptions
{
    public const string DefaultPrefix = "SE-NYO-";
    public const string DefaultBaseUrl = "https://beacon.meshat.se/api/v1";

    public string Prefix { get; private set; } = DefaultPrefix;
    public Uri BaseUrl { get; private set; } = new(DefaultBaseUrl);
    public OutputFormat Format { get; private set; } = OutputFormat.Table;
    public string? OutputPath { get; private set; }
    public string? TypeName { get; private set; }
    public int PageSize { get; private set; } = 200;
    public bool IncludeNeighbors { get; private set; }
    public bool SkipStale { get; private set; }
    public string? ApiKey { get; private set; }
    public TimeSpan Timeout { get; private set; } = TimeSpan.FromSeconds(30);
    public bool Verbose { get; private set; }
    public bool ShowHelp { get; private set; }

    private static readonly string[] KnownTypeNames = ["companion", "repeater", "room_server", "sensor"];

    public static bool TryParse(string[] args, out CliOptions options, out string? error)
    {
        options = new CliOptions();
        error = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "-h" or "--help":
                    options.ShowHelp = true;
                    return true;

                case "-p" or "--prefix":
                    if (!TryNext(args, ref i, arg, out var prefix, out error)) return false;
                    if (prefix.Length == 0) { error = "--prefix får inte vara tomt."; return false; }
                    options.Prefix = prefix;
                    break;

                case "--base-url":
                    if (!TryNext(args, ref i, arg, out var baseUrl, out error)) return false;
                    if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ||
                        (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                    {
                        error = $"Ogiltig --base-url: {baseUrl}";
                        return false;
                    }
                    options.BaseUrl = uri;
                    break;

                case "-f" or "--format":
                    if (!TryNext(args, ref i, arg, out var format, out error)) return false;
                    switch (format.ToLowerInvariant())
                    {
                        case "table": options.Format = OutputFormat.Table; break;
                        case "json": options.Format = OutputFormat.Json; break;
                        case "csv": options.Format = OutputFormat.Csv; break;
                        default:
                            error = $"Okänt format: {format}. Välj table, json eller csv.";
                            return false;
                    }
                    break;

                case "-o" or "--output":
                    if (!TryNext(args, ref i, arg, out var output, out error)) return false;
                    options.OutputPath = output;
                    break;

                case "-t" or "--type":
                    if (!TryNext(args, ref i, arg, out var typeName, out error)) return false;
                    typeName = typeName.ToLowerInvariant();
                    if (!KnownTypeNames.Contains(typeName))
                    {
                        error = $"Okänd nodtyp: {typeName}. Välj {string.Join(", ", KnownTypeNames)}.";
                        return false;
                    }
                    options.TypeName = typeName;
                    break;

                case "--page-size":
                    if (!TryNext(args, ref i, arg, out var pageSizeRaw, out error)) return false;
                    if (!int.TryParse(pageSizeRaw, out var pageSize) || pageSize is < 1 or > 200)
                    {
                        error = "--page-size måste vara 1-200 (API:t klipper allt över 200).";
                        return false;
                    }
                    options.PageSize = pageSize;
                    break;

                case "--timeout":
                    if (!TryNext(args, ref i, arg, out var timeoutRaw, out error)) return false;
                    if (!int.TryParse(timeoutRaw, out var seconds) || seconds < 1)
                    {
                        error = "--timeout måste vara ett positivt antal sekunder.";
                        return false;
                    }
                    options.Timeout = TimeSpan.FromSeconds(seconds);
                    break;

                case "--api-key":
                    if (!TryNext(args, ref i, arg, out var apiKey, out error)) return false;
                    options.ApiKey = apiKey;
                    break;

                case "--neighbors":
                    options.IncludeNeighbors = true;
                    break;

                case "--skip-stale":
                    options.SkipStale = true;
                    break;

                case "-v" or "--verbose":
                    options.Verbose = true;
                    break;

                default:
                    error = $"Okänt argument: {arg}. Kör med --help för hjälp.";
                    return false;
            }
        }

        options.ApiKey ??= Environment.GetEnvironmentVariable("MESHAT_API_KEY");
        return true;
    }

    private static bool TryNext(string[] args, ref int i, string arg, out string value, out string? error)
    {
        if (i + 1 >= args.Length)
        {
            value = "";
            error = $"{arg} kräver ett värde.";
            return false;
        }

        value = args[++i];
        error = null;
        return true;
    }

    public static string HelpText => $"""
        meshat-nodes - listar mesh-noder från beacon.meshat.se

        Användning:
          meshat-nodes [flaggor]

        Flaggor:
          -p, --prefix <text>    Namnprefix att filtrera på (standard: {DefaultPrefix})
          -f, --format <format>  table | json | csv (standard: table)
          -o, --output <fil>     Skriv resultatet till fil i stället för stdout
          -t, --type <typ>       companion | repeater | room_server | sensor
              --neighbors        Ta med varje nods kända grann-ID:n
              --skip-stale       Hoppa över noder som API:t markerar som stale
              --page-size <n>    Antal noder per API-anrop, 1-200 (standard: 200)
              --timeout <sek>    HTTP-timeout per anrop (standard: 30)
              --base-url <url>   API-bas (standard: {DefaultBaseUrl})
              --api-key <nyckel> Operatörsnyckel; läses annars från MESHAT_API_KEY
          -v, --verbose          Logga API-anropen till stderr
          -h, --help             Visa denna hjälp

        Exempel:
          meshat-nodes
          meshat-nodes --type repeater
          meshat-nodes --format json --output noder.json
          meshat-nodes --prefix SE- --format csv
        """;
}
