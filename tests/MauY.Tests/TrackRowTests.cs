using MauY.App;
using MauY.Core;

namespace MauY.Tests;

public class TrackRowTests
{
    static TrackRow Row(string path, string album = "Album inconnu", int year = 0) =>
        new(new Track(path, "t", "a", "Artiste", album, year, 0, 0, TimeSpan.Zero, "WAV", 0, 0, 0));

    [Fact]
    public void SansAlbumOnGroupeParDossier() =>
        Assert.NotEqual(Row(@"C:\x\1.wav").Group, Row(@"C:\y\2.wav").Group);

    [Fact]
    public void UnAlbumNommeResteGroupeMemeSurDeuxDossiers() =>
        Assert.Equal(Row(@"C:\cd1\1.wav", "A").Group, Row(@"C:\cd2\2.wav", "A").Group);

    [Fact]
    public void SousTitreAvecEtSansAnnee()
    {
        Assert.Equal("Artiste · 2023", Row("a", "A", 2023).Subtitle);
        Assert.Equal("Artiste", Row("a", "A").Subtitle);
    }
}
