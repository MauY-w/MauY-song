using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace MauY.Core;

/// <summary>Une version publiée. <see cref="Build"/> change à chaque nouveau zip, même sous le même numéro de version.</summary>
public record UpdateInfo(string Build, string Url, long Size);

/// <summary>
/// Mise à jour depuis la dernière release GitHub. Le numéro de version ne bouge pas : on compare
/// l'empreinte du zip publié à celle du zip déjà installé. Seule une requête GET anonyme part.
/// </summary>
public sealed class Updater
{
    public const string Api = "https://api.github.com/repos/MauY-w/MauY-song/releases/latest";
    const string AllowedPrefix = "https://github.com/MauY-w/MauY-song/releases/download/";

    readonly HttpClient http;

    public Updater(HttpMessageHandler? handler = null)
    {
        http = new HttpClient(handler ?? new HttpClientHandler()) { Timeout = TimeSpan.FromMinutes(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MauY-song-updater");
    }

    /// <summary>Le zip de la dernière release, ou null (hors ligne, pas de release, pas de zip).</summary>
    public async Task<UpdateInfo?> LatestAsync(CancellationToken ct = default)
    {
        try
        {
            using var response = await http.GetAsync(Api, ct);
            if (!response.IsSuccessStatusCode) return null;
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if (!json.RootElement.TryGetProperty("assets", out var assets)) return null;
            foreach (var asset in assets.EnumerateArray())
            {
                string? Text(string name) => asset.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                var url = Text("browser_download_url");
                if (url is null || !url.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || !url.StartsWith(AllowedPrefix, StringComparison.Ordinal)) continue;
                var build = Text("digest") ?? Text("updated_at");
                if (build is null) continue;
                var size = asset.TryGetProperty("size", out var s) && s.TryGetInt64(out var n) ? n : 0;
                return new UpdateInfo(build, url, size);
            }
            return null;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException) { return null; }
    }

    /// <summary>Télécharge et décompresse dans <paramref name="work"/> ; renvoie le dossier qui contient l'application.</summary>
    public async Task<string> DownloadAsync(UpdateInfo info, string work, CancellationToken ct = default)
    {
        if (!info.Url.StartsWith(AllowedPrefix, StringComparison.Ordinal)) throw new InvalidOperationException("Adresse de mise à jour refusée.");
        if (Directory.Exists(work)) Directory.Delete(work, true);
        Directory.CreateDirectory(work);
        var zip = Path.Combine(work, "update.zip");
        using (var response = await http.GetAsync(info.Url, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            response.EnsureSuccessStatusCode();
            await using var file = File.Create(zip);
            await response.Content.CopyToAsync(file, ct);
        }
        if (info.Build.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
        {
            await using var check = File.OpenRead(zip);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(check, ct));
            if (!hash.Equals(info.Build[7..], StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Le fichier téléchargé est corrompu.");
        }
        var files = Path.Combine(work, "files");
        ZipFile.ExtractToDirectory(zip, files);
        File.Delete(zip);
        // Le zip contient un seul dossier racine.
        var top = Directory.GetDirectories(files);
        return top.Length == 1 && Directory.GetFiles(files).Length == 0 ? top[0] : files;
    }

    /// <summary>Script qui attend la fermeture, copie les fichiers puis relance.</summary>
    public static string Script(string source, string target, int pid, string exe) =>
        "@echo off\r\n" +
        ":wait\r\n" +
        $"tasklist /FI \"PID eq {pid}\" /NH | find \"{pid}\" >nul\r\n" +
        "if not errorlevel 1 (\r\n  ping -n 2 127.0.0.1 >nul\r\n  goto wait\r\n)\r\n" +
        $"robocopy \"{source}\" \"{target}\" /E /IS /IT /R:10 /W:1 >nul\r\n" +
        $"start \"\" \"{exe}\"\r\n" +
        "ping -n 2 127.0.0.1 >nul\r\n" +
        $"rmdir /s /q \"{Path.GetDirectoryName(source)}\"\r\n";

    /// <summary>Lance le script ; l'appelant ferme ensuite l'application.</summary>
    public static void Apply(string source, string target, int pid, string exe)
    {
        var script = Path.Combine(Path.GetDirectoryName(source)!, "update.cmd");
        File.WriteAllText(script, Script(source, target, pid, exe));
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c \"{script}\"")
        { CreateNoWindow = true, UseShellExecute = false });
    }
}
