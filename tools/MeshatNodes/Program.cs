using System.Net.Http.Headers;
using System.Text;
using MeshatNodes;

return await RunAsync(args);

static async Task<int> RunAsync(string[] args)
{
    if (!CliOptions.TryParse(args, out var options, out var error))
    {
        Console.Error.WriteLine(error);
        Console.Error.WriteLine("Kör med --help för hjälp.");
        return 2;
    }

    if (options.ShowHelp)
    {
        Console.WriteLine(CliOptions.HelpText);
        return 0;
    }

    TrySetUtf8Output();

    using var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        cts.Cancel();
        Console.Error.WriteLine("Avbryter...");
    };

    try
    {
        using var http = CreateHttpClient(options);
        var client = new BeaconClient(http, options.Verbose);

        var fetched = await client.GetNodesAsync(
            options.Prefix,
            options.TypeName,
            options.PageSize,
            options.IncludeNeighbors,
            cts.Token);

        // API:t matchar namn var som helst i strängen, så vi kräver själva prefixet här.
        var nodes = fetched
            .Where(n => n.Name.StartsWith(options.Prefix, StringComparison.OrdinalIgnoreCase))
            .Where(n => !options.SkipStale || !n.Stale)
            .OrderBy(n => n.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var rendered = Formatters.Render(nodes, options.Prefix, options.Format);

        if (options.OutputPath is { } path)
        {
            var full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full) ?? ".");
            await File.WriteAllTextAsync(full, rendered, new UTF8Encoding(false), cts.Token);
            Console.Error.WriteLine($"Skrev {nodes.Count} noder till {full}");
        }
        else
        {
            Console.Out.Write(rendered);
        }

        if (nodes.Count == 0)
        {
            Console.Error.WriteLine($"Inga noder med prefixet \"{options.Prefix}\" hittades.");
        }
        else if (options.Format == OutputFormat.Table && options.OutputPath is null)
        {
            Console.Error.WriteLine($"{nodes.Count} noder med prefixet \"{options.Prefix}\".");
        }

        return 0;
    }
    catch (OperationCanceledException)
    {
        Console.Error.WriteLine("Avbrutet.");
        return 1;
    }
    catch (BeaconApiException ex)
    {
        Console.Error.WriteLine($"Fel från API:t: {ex.Message}");
        return 1;
    }
    catch (HttpRequestException ex)
    {
        Console.Error.WriteLine($"Kunde inte nå {options.BaseUrl}: {ex.Message}");
        return 1;
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine($"Kunde inte skriva filen: {ex.Message}");
        return 1;
    }
    catch (InvalidOperationException ex)
    {
        Console.Error.WriteLine($"Fel: {ex.Message}");
        return 1;
    }
}

static HttpClient CreateHttpClient(CliOptions options)
{
    var baseUrl = options.BaseUrl.AbsoluteUri.EndsWith('/')
        ? options.BaseUrl
        : new Uri(options.BaseUrl.AbsoluteUri + "/");

    var http = new HttpClient
    {
        BaseAddress = baseUrl,
        Timeout = options.Timeout,
    };

    http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("meshat-nodes", "1.0"));

    if (!string.IsNullOrWhiteSpace(options.ApiKey))
    {
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
    }

    return http;
}

static void TrySetUtf8Output()
{
    try
    {
        Console.OutputEncoding = Encoding.UTF8;
    }
    catch (IOException)
    {
        // Ingen konsol kopplad (t.ex. omdirigerad utdata) - strunt samma.
    }
}
