using System.Collections.Concurrent;
using System.Net.Http;
using System.Text.Json;

namespace MauY.Core;

/// <summary>
/// Adresse de la pochette d'un titre, pour Discord (qui n'accepte qu'une adresse web, pas un fichier local).
/// Interroge Deezer avec l'artiste et le titre seulement ; le résultat est gardé en mémoire.
/// </summary>
public sealed class OnlineCover
{
    readonly HttpClient http;
    readonly ConcurrentDictionary<string, string?> found = new();

    public OnlineCover(HttpMessageHandler? handler = null)
    {
        http = new HttpClient(handler ?? new HttpClientHandler()) { Timeout = TimeSpan.FromSeconds(4) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MauY-song");
    }

    public async Task<string?> FindAsync(Track t, CancellationToken ct = default)
    {
        if (t.Title.Length == 0 || t.Artist is "" or "Artiste inconnu") return null;
        var key = t.Artist + "\n" + t.Title;
        if (found.TryGetValue(key, out var known)) return known;
        string? url = null;
        try
        {
            // D'abord une recherche stricte, puis une recherche libre (les titres entre parenthèses la font échouer).
            url = await Search($"artist:\"{t.Artist}\" track:\"{t.Title}\"", ct) ?? await Search($"{t.Artist} {t.Title}", ct);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException) { return null; }   // hors ligne : on réessaiera
        found[key] = url;
        return url;
    }

    async Task<string?> Search(string query, CancellationToken ct)
    {
        using var response = await http.GetAsync("https://api.deezer.com/search?limit=1&q=" + Uri.EscapeDataString(query), ct);
        if (!response.IsSuccessStatusCode) return null;
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        if (!json.RootElement.TryGetProperty("data", out var data) || data.GetArrayLength() == 0) return null;
        if (!data[0].TryGetProperty("album", out var album)) return null;
        foreach (var size in new[] { "cover_xl", "cover_big", "cover_medium" })
            if (album.TryGetProperty(size, out var v) && v.GetString() is { } url && url.StartsWith("https://", StringComparison.Ordinal))
                return url;
        return null;
    }
}
