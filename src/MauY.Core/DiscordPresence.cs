using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace MauY.Core;

/// <summary>
/// Affiche « Écoute … » sur Discord, comme Spotify. Tout passe par le Discord ouvert sur ce PC
/// (tuyau local) : rien n'est envoyé par le lecteur lui-même. Sans identifiant d'application, ne fait rien.
/// </summary>
public sealed class DiscordPresence : IDisposable
{
    /// <summary>Identifiant de l'application créée sur discord.com/developers (public, pas un secret).</summary>
    public const string DefaultClientId = "1580206494433939468";
    public const string RepositoryUrl = "https://github.com/MauY-w/MauY-song";

    readonly string clientId, pipePrefix;
    readonly object gate = new();
    readonly OnlineCover covers = new();

    /// <summary>Chercher la pochette sur internet (Deezer) pour l'afficher sur Discord.</summary>
    public volatile bool OnlineCovers = true;
    (Track? Track, double Position)? pending;
    bool running, disposed;
    NamedPipeClientStream? pipe;
    DateTime nextTry = DateTime.MinValue;

    public DiscordPresence(string clientId = DefaultClientId, string pipePrefix = "discord-ipc-")
    {
        this.clientId = clientId;
        this.pipePrefix = pipePrefix;
    }

    public bool Available => clientId.Length > 0;

    /// <summary>Montre ce titre (null : efface). Les envois sont espacés pour respecter la limite de Discord.</summary>
    public void Set(Track? track, double position)
    {
        if (!Available || disposed) return;
        lock (gate)
        {
            pending = (track, position);
            if (running) return;
            running = true;
        }
        Task.Run(Loop);
    }

    void Loop()
    {
        while (true)
        {
            (Track? Track, double Position) p;
            lock (gate)
            {
                if (pending is not { } next || disposed) { running = false; return; }
                p = next;
                pending = null;
            }
            try { Send(p.Track, p.Position); }
            catch (Exception e) when (e is IOException or TimeoutException or ObjectDisposedException or InvalidOperationException or JsonException) { Close(); }
            Thread.Sleep(1500);
        }
    }

    void Send(Track? track, double position)
    {
        if (!Connect()) return;
        string? cover = null;
        if (track is not null && OnlineCovers)
        {
            try { cover = covers.FindAsync(track).GetAwaiter().GetResult(); }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { }
        }
        WriteFrame(1, ActivityJson(track, position, Environment.ProcessId, Guid.NewGuid(), DateTimeOffset.UtcNow, cover));
        ReadFrame();
    }

    bool Connect()
    {
        if (pipe is { IsConnected: true }) return true;
        Close();
        if (DateTime.UtcNow < nextTry) return false;
        nextTry = DateTime.UtcNow.AddSeconds(15);   // Discord fermé : on ne réessaie pas à chaque titre
        for (int i = 0; i < 10; i++)
        {
            var candidate = new NamedPipeClientStream(".", pipePrefix + i, PipeDirection.InOut);
            try { candidate.Connect(200); }
            catch (Exception e) when (e is TimeoutException or IOException) { candidate.Dispose(); continue; }
            pipe = candidate;
            WriteFrame(0, JsonSerializer.Serialize(new { v = 1, client_id = clientId }));
            ReadFrame();
            nextTry = DateTime.MinValue;
            return true;
        }
        return false;
    }

    void WriteFrame(int opcode, string json)
    {
        var bytes = Frame(opcode, json);
        pipe!.Write(bytes);
        pipe.Flush();
    }

    string ReadFrame()
    {
        var head = new byte[8];
        pipe!.ReadExactly(head);
        var length = BitConverter.ToInt32(head, 4);
        if (length is < 0 or > 1 << 20) throw new IOException("Réponse Discord invalide.");
        var body = new byte[length];
        pipe.ReadExactly(body);
        return Encoding.UTF8.GetString(body);
    }

    void Close()
    {
        try { pipe?.Dispose(); } catch (IOException) { }
        pipe = null;
    }

    public void Dispose()
    {
        lock (gate) { disposed = true; pending = null; }
        Close();
    }

    /// <summary>Un message du protocole : opcode (4 octets), taille (4 octets), JSON UTF-8.</summary>
    public static byte[] Frame(int opcode, string json)
    {
        var body = Encoding.UTF8.GetBytes(json);
        var frame = new byte[8 + body.Length];
        BitConverter.GetBytes(opcode).CopyTo(frame, 0);
        BitConverter.GetBytes(body.Length).CopyTo(frame, 4);
        body.CopyTo(frame, 8);
        return frame;
    }

    static string Clip(string text)
    {
        text = text.Length > 120 ? text[..120] : text;
        return text.Length < 2 ? text + "  " : text;   // Discord refuse moins de 2 caractères
    }

    public static string ActivityJson(Track? track, double position, int pid, Guid nonce, DateTimeOffset now, string? cover = null)
    {
        object? activity = null;
        if (track is not null)
        {
            var timestamps = new Dictionary<string, long> { ["start"] = now.ToUnixTimeSeconds() - (long)position };
            if (track.Duration > TimeSpan.Zero)
                timestamps["end"] = timestamps["start"] + (long)Math.Round(track.Duration.TotalSeconds);
            activity = new
            {
                type = 2,   // « Écoute »
                details = Clip(track.Title),
                state = Clip(track.Artist),
                timestamps,
                // La pochette du titre en grand, le logo de l'application en petit ; sans pochette, le logo seul.
                assets = cover is null
                    ? new { large_image = "logo", large_text = "MauY-song", small_image = (string?)null, small_text = (string?)null }
                    : new { large_image = cover, large_text = Clip(track.Album), small_image = (string?)"logo", small_text = (string?)"MauY-song" },
                buttons = new[] { new { label = "MauY-song sur GitHub", url = RepositoryUrl } },
            };
        }
        return JsonSerializer.Serialize(new { cmd = "SET_ACTIVITY", args = new { pid, activity }, nonce = nonce.ToString() });
    }
}
