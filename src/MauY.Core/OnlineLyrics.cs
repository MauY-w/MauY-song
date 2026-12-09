using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MauY.Core;

/// <summary>Paroles de lrclib.net. Seuls titre, artiste, album et durée sont envoyés.</summary>
public sealed class OnlineLyrics
{
    readonly string cache;
    readonly HttpClient http;

    public OnlineLyrics(string cacheFolder, HttpMessageHandler? handler = null)
    {
        cache = cacheFolder;
        http = new HttpClient(handler ?? new HttpClientHandler()) { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("AudioPlayer/1.0");
    }

    public async Task<Lyrics?> FindAsync(Track t, CancellationToken ct = default)
    {
        if (t.Artist is "" or "Artiste inconnu" || t.Title.Length == 0) return null;
        var query = $"artist_name={Uri.EscapeDataString(t.Artist)}&track_name={Uri.EscapeDataString(t.Title)}";
        if (t.Album is not ("" or "Album inconnu")) query += $"&album_name={Uri.EscapeDataString(t.Album)}";
        if (t.Duration > TimeSpan.Zero) query += $"&duration={(int)Math.Round(t.Duration.TotalSeconds)}";

        // Gardées dans les données du lecteur, jamais à côté de la musique.
        var file = Path.Combine(cache, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(query)))[..24] + ".lrc");
        try
        {
            if (File.Exists(file)) return Lyrics.Parse(await File.ReadAllTextAsync(file, ct), "lrclib.net");
            using var response = await http.GetAsync("https://lrclib.net/api/get?" + query, ct);
            if (!response.IsSuccessStatusCode) return null;
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            string? Text(string name) => json.RootElement.TryGetProperty(name, out var v) ? v.GetString() : null;
            var found = Text("syncedLyrics") is { Length: > 0 } synced ? synced : Text("plainLyrics");
            if (found is null || Lyrics.Parse(found, "lrclib.net") is not { } lyrics) return null;
            Directory.CreateDirectory(cache);
            await File.WriteAllTextAsync(file, found, ct);
            return lyrics;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException
            or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
