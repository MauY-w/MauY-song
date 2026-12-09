using MauY.Core;

namespace MauY.Tests;

public class TagReaderTests
{
    [Fact]
    public void FichierSansTags()
    {
        var t = TagReader.Read(TestAudio.Wav(TestAudio.TempDir(), "morceau.wav"))!;
        Assert.Equal("morceau", t.Title);
        Assert.Equal("Album inconnu", t.Album);
        Assert.Equal("Artiste inconnu", t.Artist);
        Assert.Equal(44100, t.SampleRate);
    }

    [Fact]
    public void LitLesTags()
    {
        var p = TestAudio.Wav(TestAudio.TempDir(), "x.wav");
        TestAudio.Tag(p, "Titre", "Artiste", "Album", 2023, 2);
        var t = TagReader.Read(p)!;
        Assert.Equal(("Titre", "Artiste", "Album", 2023, 2), (t.Title, t.Artist, t.Album, t.Year, t.Number));
        Assert.Equal("Artiste", t.AlbumArtist);
    }

    [Fact]
    public void FichierCorrompu() =>
        Assert.Null(TagReader.Read(TestAudio.Junk(TestAudio.TempDir(), "a.flac")));

    [Theory]
    [InlineData("a.FLAC", true)]
    [InlineData("a.mp4", true)]
    [InlineData("a.dsf", true)]
    [InlineData("a.jpg", false)]
    [InlineData("a.mkv", false)]
    public void ExtensionsAudio(string name, bool expected) =>
        Assert.Equal(expected, TagReader.IsAudio(name));
}
