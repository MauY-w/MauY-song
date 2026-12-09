using MauY.Audio;
using MauY.Core;

namespace MauY.Tests;

public class ToolsTests
{
    readonly string dir = TestAudio.TempDir();

    static byte[] Samples(string wav)
    {
        var all = File.ReadAllBytes(wav);
        var at = all.AsSpan().IndexOf("data"u8);
        return all[(at + 8)..(at + 8 + BitConverter.ToInt32(all, at + 4))];
    }

    string Noise(string name)
    {
        var path = TestAudio.Wav(dir, name);
        var all = File.ReadAllBytes(path);
        var noise = new byte[all.Length - 44];
        new Random(9).NextBytes(noise);
        noise.CopyTo(all, 44);
        File.WriteAllBytes(path, all);
        return path;
    }

    [Fact]
    public void ModifierLesTagsNeToucheNiLAudioNiLesAutresChamps()
    {
        var p = Noise("a.wav");
        var audio = Samples(p);
        TestAudio.Tag(p, "Ancien", "Artiste", "Album", 2000, 3);

        TagWriter.Write(p, new TagChanges(Title: "Nouveau", Year: 2024, Genre: "Jazz"));

        var t = TagReader.Read(p)!;
        Assert.Equal(("Nouveau", "Artiste", "Album", 2024, 3, "Jazz"), (t.Title, t.Artist, t.Album, t.Year, t.Number, t.Genre));
        Assert.Equal(audio, Samples(p));
        Assert.Single(Directory.GetFiles(dir));   // pas de fichier temporaire oublié
    }

    [Fact]
    public void UnEchecDEcritureLaisseLOriginalIntact()
    {
        var p = TestAudio.Junk(dir, "casse.flac");
        var before = File.ReadAllBytes(p);
        Assert.ThrowsAny<Exception>(() => TagWriter.Write(p, new TagChanges(Title: "x")));
        Assert.Equal(before, File.ReadAllBytes(p));
        Assert.Single(Directory.GetFiles(dir));
    }

    [Theory]
    [InlineData("FLAC", ".flac")]
    [InlineData("WAV", ".wav")]
    [InlineData("MP3", ".mp3")]
    [InlineData("Opus", ".opus")]
    [InlineData("AAC", ".m4a")]
    public async Task ConvertirGardeLesTagsEtNEcraseJamais(string preset, string extension)
    {
        var source = Noise("morceau.wav");
        TestAudio.Tag(source, "Titre", "Artiste", "Album", 2021, 4);
        var format = Converter.Formats.Single(f => f.Name == preset);
        var output = Path.Combine(dir, "sortie");

        var first = await Converter.ConvertAsync(source, output, format);
        var second = await Converter.ConvertAsync(source, output, format);

        Assert.Equal(Path.Combine(output, "morceau" + extension), first);
        Assert.Equal(Path.Combine(output, "morceau (2)" + extension), second);
        var t = TagReader.Read(first)!;
        Assert.Equal(("Titre", "Artiste", "Album"), (t.Title, t.Artist, t.Album));
        Assert.Equal(2, Directory.GetFiles(output).Length);
    }

    [Fact]
    public async Task LaConversionEnFlacEstSansPerte()
    {
        var source = Noise("a.wav");
        var flac = await Converter.ConvertAsync(source, dir, Converter.Formats.Single(f => f.Name == "FLAC"));
        var back = await Converter.ConvertAsync(flac, Path.Combine(dir, "retour"), Converter.Formats.Single(f => f.Name == "WAV"));
        var original = Samples(source);
        Assert.Equal(original, Samples(back)[..original.Length]);
    }

    [Fact]
    public async Task ConvertirUnFichierIllisibleEchouePropement()
    {
        var output = Path.Combine(dir, "sortie");
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Converter.ConvertAsync(TestAudio.Junk(dir, "casse.flac"), output, Converter.Formats[0]));
        Assert.Empty(Directory.GetFiles(output));
    }
}
