namespace MauY.Core;

public static class Covers
{
    static readonly string[] Names =
        ["cover.jpg", "folder.jpg", "front.jpg", "cover.png", "folder.png", "front.png", "cover.jpeg"];

    public static byte[]? For(string trackPath)
    {
        try
        {
            using var f = TagLib.File.Create(trackPath);
            if (f.Tag.Pictures.FirstOrDefault()?.Data.Data is { Length: > 0 } embedded) return embedded;
        }
        catch (Exception) { /* pas de tags lisibles : on regarde le dossier */ }

        try
        {
            var dir = Path.GetDirectoryName(trackPath)!;
            var file = Names.Select(n => Path.Combine(dir, n)).FirstOrDefault(File.Exists);
            return file is null ? null : File.ReadAllBytes(file);
        }
        catch (Exception) { return null; }
    }
}
