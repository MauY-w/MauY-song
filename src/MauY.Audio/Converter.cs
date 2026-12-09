using System.Runtime.InteropServices;
using static MauY.Audio.MpvNative;

namespace MauY.Audio;

public record AudioFormat(string Name, string Extension, string Codec, string Options, string Description);

public static class Converter
{
    public static readonly IReadOnlyList<AudioFormat> Formats =
    [
        new("FLAC", ".flac", "flac", "compression_level=8", "sans perte, compressé"),
        new("WAV", ".wav", "", "", "sans perte, non compressé"),
        new("MP3", ".mp3", "libmp3lame", "q=0", "qualité maximale à débit variable (V0)"),
        new("Opus", ".opus", "libopus", "b=192k", "192 kbps, excellent pour un téléphone"),
        new("AAC", ".m4a", "aac", "b=256k", "256 kbps"),
    ];

    /// <summary>Convertit vers un nouveau fichier du dossier, sans jamais écraser. Rend son chemin.</summary>
    public static Task<string> ConvertAsync(string source, string folder, AudioFormat format, CancellationToken ct = default) =>
        Task.Run(() => Convert(source, folder, format, ct), ct);

    static string Convert(string source, string folder, AudioFormat format, CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        var temp = Path.Combine(folder, $".mauy-{Guid.NewGuid():N}{format.Extension}");
        try
        {
            Encode(source, temp, format, ct);
            if (!File.Exists(temp) || new FileInfo(temp).Length < 100)
                throw new InvalidOperationException($"Conversion impossible : {Path.GetFileName(source)}");
            CopyTags(source, temp);

            var name = Path.GetFileNameWithoutExtension(source);
            var target = Path.Combine(folder, name + format.Extension);
            for (int i = 2; File.Exists(target); i++) target = Path.Combine(folder, $"{name} ({i}){format.Extension}");
            File.Move(temp, target);
            return target;
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    static void Encode(string source, string target, AudioFormat format, CancellationToken ct)
    {
        // WAV : même précision que la source (mpv choisit le codec PCM d'après le format décodé).
        var codec = format.Codec.Length > 0 ? format.Codec : PcmCodec(source);
        var mpv = mpv_create();
        try
        {
            foreach (var (name, value) in new[]
            {
                ("config", "no"), ("load-scripts", "no"), ("terminal", "no"), ("vid", "no"), ("sid", "no"),
                ("audio-display", "no"), ("idle", "once"), ("o", target), ("oac", codec), ("oacopts", format.Options),
                ("audio-swresample-o", "resampler=soxr,precision=28,cutoff=0.95"),
            })
                if (value.Length > 0) mpv_set_option_string(mpv, name, value);
            if (mpv_initialize(mpv) < 0) throw new InvalidOperationException("Impossible d'initialiser mpv.");
            Command(mpv, "loadfile", source);
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var e = Marshal.PtrToStructure<Event>(mpv_wait_event(mpv, 0.2));
                if (e.Id == Shutdown) return;
                if (e.Id != EndFile) continue;
                if (Marshal.PtrToStructure<EndFileData>(e.Data).Reason == EndError)
                    throw new InvalidOperationException($"Conversion impossible : {Path.GetFileName(source)}");
                return;
            }
        }
        finally
        {
            mpv_terminate_destroy(mpv);   // termine l'écriture du fichier
        }
    }

    static string PcmCodec(string source)
    {
        try
        {
            using var f = TagLib.File.Create(source);
            return f.Properties.BitsPerSample switch { > 16 => "pcm_s24le", > 0 => "pcm_s16le", _ => "pcm_s24le" };
        }
        catch (Exception) { return "pcm_s24le"; }
    }

    // mpv recopie le texte ; la pochette, et ce qu'il oublie, passent par TagLib.
    static void CopyTags(string source, string target)
    {
        try
        {
            using var from = TagLib.File.Create(source);
            using var to = TagLib.File.Create(target);
            from.Tag.CopyTo(to.Tag, true);
            to.Tag.Pictures = from.Tag.Pictures;
            to.Save();
        }
        catch (Exception) { /* un format sans tags lisibles : le son converti reste valable */ }
    }
}
