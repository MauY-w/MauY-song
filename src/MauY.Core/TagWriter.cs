namespace MauY.Core;

/// <summary>null = ne pas toucher au champ.</summary>
public record TagChanges(
    string? Title = null, string? Artist = null, string? AlbumArtist = null, string? Album = null,
    string? Genre = null, int? Year = null, int? Number = null, int? Disc = null);

public static class TagWriter
{
    /// <summary>
    /// La seule opération du lecteur qui modifie un fichier audio. On écrit dans une copie,
    /// qui ne remplace l'original qu'une fois entièrement réussie.
    /// </summary>
    public static void Write(string path, TagChanges c)
    {
        var copy = Path.Combine(Path.GetDirectoryName(path)!,
            $".mauy-{Guid.NewGuid():N}{Path.GetExtension(path)}");
        File.Copy(path, copy);
        try
        {
            using (var f = TagLib.File.Create(copy))
            {
                var tag = f.Tag;
                if (c.Title is not null) tag.Title = c.Title;
                if (c.Artist is not null) tag.Performers = [c.Artist];
                if (c.AlbumArtist is not null) tag.AlbumArtists = [c.AlbumArtist];
                if (c.Album is not null) tag.Album = c.Album;
                if (c.Genre is not null) tag.Genres = [c.Genre];
                if (c.Year is { } year) tag.Year = (uint)Math.Max(0, year);
                if (c.Number is { } number) tag.Track = (uint)Math.Max(0, number);
                if (c.Disc is { } disc) tag.Disc = (uint)Math.Max(0, disc);
                f.Save();
            }
            File.Move(copy, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(copy)) File.Delete(copy);
        }
    }
}
