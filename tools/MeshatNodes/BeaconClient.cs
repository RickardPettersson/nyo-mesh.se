using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MeshatNodes;

/// <summary>Klient mot MeshCore Beacon API (GET /nodes med cursor-paginering).</summary>
internal sealed class BeaconClient(HttpClient http, bool verbose)
{
    private const int MaxPages = 500;
    private const int MaxAttempts = 3;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// Hämtar alla noder vars namn innehåller <paramref name="namePart"/>. API:t gör
    /// partiell matchning, så anroparen får själv avgöra om träffen räknas.
    /// </summary>
    public async Task<List<NodeSummary>> GetNodesAsync(
        string namePart,
        string? typeName,
        int pageSize,
        bool includeNeighbors,
        CancellationToken ct)
    {
        var nodes = new List<NodeSummary>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        long? cursor = null;

        for (var page = 1; page <= MaxPages; page++)
        {
            var url = BuildUrl(namePart, typeName, pageSize, includeNeighbors, cursor);
            Log($"GET {url}");

            var result = await GetPageAsync(url, ct);
            foreach (var node in result.Items)
            {
                if (seenIds.Add(node.Id))
                {
                    nodes.Add(node);
                }
            }

            Log($"  {result.Items.Count} noder, hasMore={result.HasMore}, nextCursor={result.NextCursor}");

            if (!result.HasMore || result.NextCursor is null || result.Items.Count == 0)
            {
                break;
            }

            // Skydd mot en cursor som inte rör sig - annars snurrar vi för evigt.
            if (cursor == result.NextCursor)
            {
                Log("  cursor står still, avbryter pagineringen");
                break;
            }

            cursor = result.NextCursor;

            if (page == MaxPages)
            {
                throw new InvalidOperationException(
                    $"Avbröt efter {MaxPages} sidor - resultatet verkar inte ta slut.");
            }
        }

        return nodes;
    }

    private string BuildUrl(string namePart, string? typeName, int pageSize, bool includeNeighbors, long? cursor)
    {
        var query = new List<string>
        {
            $"name={Uri.EscapeDataString(namePart)}",
            $"limit={pageSize}",
        };

        if (typeName is not null)
        {
            query.Add($"typeName={Uri.EscapeDataString(typeName)}");
        }

        if (includeNeighbors)
        {
            query.Add("neighbors=true");
        }

        if (cursor is not null)
        {
            query.Add($"cursor={cursor}");
        }

        return $"nodes?{string.Join('&', query)}";
    }

    private async Task<Page<NodeSummary>> GetPageAsync(string url, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);

                if (!response.IsSuccessStatusCode)
                {
                    if (IsTransient(response.StatusCode) && attempt < MaxAttempts)
                    {
                        await DelayBeforeRetryAsync(attempt, $"HTTP {(int)response.StatusCode}", ct);
                        continue;
                    }

                    throw new BeaconApiException(await DescribeFailureAsync(response, ct));
                }

                return await response.Content.ReadFromJsonAsync<Page<NodeSummary>>(JsonOptions, ct)
                       ?? new Page<NodeSummary>();
            }
            catch (HttpRequestException ex) when (attempt < MaxAttempts)
            {
                await DelayBeforeRetryAsync(attempt, ex.Message, ct);
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested && attempt < MaxAttempts)
            {
                await DelayBeforeRetryAsync(attempt, "timeout", ct);
            }
        }
    }

    private static bool IsTransient(HttpStatusCode status) =>
        status is HttpStatusCode.RequestTimeout
            or HttpStatusCode.TooManyRequests
            or HttpStatusCode.InternalServerError
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout;

    private static async Task<string> DescribeFailureAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var body = await response.Content.ReadAsStringAsync(ct);
        var detail = body;

        try
        {
            var apiError = JsonSerializer.Deserialize<ApiError>(body, JsonOptions);
            detail = apiError?.Message ?? apiError?.Error ?? body;
        }
        catch (JsonException)
        {
            // Inget JSON-fel att packa upp, vi använder råa svaret.
        }

        detail = detail.Trim();
        var suffix = detail.Length == 0 ? "" : $": {Truncate(detail, 300)}";
        return $"API:t svarade {(int)response.StatusCode} {response.ReasonPhrase}{suffix}";
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max] + "...";

    private async Task DelayBeforeRetryAsync(int attempt, string reason, CancellationToken ct)
    {
        var delay = TimeSpan.FromMilliseconds(500 * attempt);
        Log($"  försök {attempt} misslyckades ({reason}), nytt försök om {delay.TotalMilliseconds:F0} ms");
        await Task.Delay(delay, ct);
    }

    private void Log(string message)
    {
        if (verbose)
        {
            Console.Error.WriteLine(message);
        }
    }
}

/// <summary>Fel som API:t rapporterat och som inte är värt en stacktrace.</summary>
internal sealed class BeaconApiException(string message) : Exception(message);
