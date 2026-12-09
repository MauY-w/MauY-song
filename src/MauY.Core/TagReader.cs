namespace MauY.Core;

public static class TagReader
{
    static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".m4a", ".mp4", ".aac", ".wav", ".ogg", ".oga", ".opus", ".wma",
        ".aiff", ".aif", ".ape", ".wv", ".mpc", ".dsf", ".dff", ".alac", ".tta", ".mka",
    };

    public static bool IsAudio(string path) => Extensions.Contains(Path.GetExtension(path));

    /// <summary>Lit les tags ; null si le fichier est illisible. N'écrit jamais.</summary>
    public static Track? Read(string path)
    {
        try
        {
            var modified = File.GetLastWriteTimeUtc(path).Ticks;
            var codec = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
            var name = Path.GetFileNameWithoutExtension(path);
            try
            {
                using var f = TagLib.File.Create(path);
                var tag = f.Tag;
                var artist = Or(tag.FirstPerformer, tag.FirstAlbumArtist, "Artiste inconnu");
                return new Track(path, Or(tag.Title, name), artist, Or(tag.FirstAlbumArtist, artist),
                    Or(tag.Album, "Album inconnu"), (int)tag.Year, (int)tag.Disc, (int)tag.Track,
                    f.Properties?.Duration ?? TimeSpan.Zero, codec,
                    f.Properties?.AudioBitrate ?? 0, f.Properties?.AudioSampleRate ?? 0, modified,
                    tag.JoinedGenres ?? "");
            }
            catch (TagLib.UnsupportedFormatException)
            {
                // TagLib ne connaît pas ce format : mpv saura quand même le lire.
                return new Track(path, name, "Artiste inconnu", "Artiste inconnu", "Album inconnu",
                    0, 0, 0, TimeSpan.Zero, codec, 0, 0, modified);
            }
        }
        catch (Exception)
        {
            return null;
        }
    }

    static string Or(params string?[] values) => values.First(v => !string.IsNullOrWhiteSpace(v))!;
}
