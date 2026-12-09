namespace MauY.Tests;

static class TestAudio
{
    public static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), "mauy-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    /// <summary>Écrit un WAV 16 bits stéréo silencieux et valide.</summary>
    public static string Wav(string dir, string name, int sampleRate = 44100, double seconds = 1)
    {
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name);
        int data = (int)(sampleRate * seconds) * 4;
        using var w = new BinaryWriter(File.Create(path));
        w.Write("RIFF"u8); w.Write(36 + data); w.Write("WAVEfmt "u8);
        w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(sampleRate);
        w.Write(sampleRate * 4); w.Write((short)4); w.Write((short)16);
        w.Write("data"u8); w.Write(data); w.Write(new byte[data]);
        return path;
    }

    public static string Junk(string dir, string name)
    {
        var path = Path.Combine(dir, name);
        var bytes = new byte[100];
        new Random(1).NextBytes(bytes);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    public static void Tag(string path, string title, string artist, string album, uint year = 0, uint track = 0)
    {
        using var f = TagLib.File.Create(path);
        f.Tag.Title = title;
        f.Tag.Performers = [artist];
        f.Tag.Album = album;
        f.Tag.Year = year;
        f.Tag.Track = track;
        f.Save();
    }
}
