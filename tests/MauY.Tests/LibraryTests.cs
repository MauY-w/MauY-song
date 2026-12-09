using MauY.Core;

namespace MauY.Tests;

public class LibraryTests
{
    static Library New() => new(Path.Combine(TestAudio.TempDir(), "library.db"));

    static async Task<Library> Scanned(string folder)
    {
        var lib = New();
        lib.AddFolder(folder);
        await lib.ScanAsync();
        return lib;
    }

    [Fact]
    public async Task ScanAjouteSousDossiers()
    {
        var d = TestAudio.TempDir();
        TestAudio.Wav(d, "a.wav");
        TestAudio.Wav(Path.Combine(d, "sous"), "b.wav");
        using var lib = await Scanned(d);
        Assert.Equal(2, lib.Search("").Count);
    }

    [Fact]
    public async Task RescanRetireUnFichierSupprime()
    {
        var d = TestAudio.TempDir();
        var a = TestAudio.Wav(d, "a.wav");
        TestAudio.Wav(d, "b.wav");
        using var lib = await Scanned(d);
        File.Delete(a);
        await lib.ScanAsync();
        Assert.Equal("b", Assert.Single(lib.Search("")).Title);
    }

    [Fact]
    public async Task DossierAbsentConserveLesTitres()
    {
        var d = TestAudio.TempDir();
        TestAudio.Wav(d, "a.wav");
        using var lib = await Scanned(d);
        Directory.Move(d, d + "-debranche");
        await lib.ScanAsync();
        Assert.Single(lib.Search(""));
    }

    [Fact]
    public async Task FichierCorrompuIgnore()
    {
        var d = TestAudio.TempDir();
        TestAudio.Wav(d, "a.wav");
        TestAudio.Junk(d, "b.flac");
        using var lib = await Scanned(d);
        Assert.Single(lib.Search(""));
    }

    [Fact]
    public async Task RechercheSansAccentsNiCasse()
    {
        var d = TestAudio.TempDir();
        TestAudio.Tag(TestAudio.Wav(d, "a.wav"), "Mélodie", "X", "Y");
        using var lib = await Scanned(d);
        Assert.Single(lib.Search("MELO"));
        Assert.Empty(lib.Search("zzz"));
    }

    [Fact]
    public async Task RechercheMultiMots()
    {
        var d = TestAudio.TempDir();
        TestAudio.Tag(TestAudio.Wav(d, "a.wav"), "La cité", "Gambino La MG", "Gambinerie");
        TestAudio.Tag(TestAudio.Wav(d, "b.wav"), "Aladdin", "Gambino La MG", "Gambinerie");
        using var lib = await Scanned(d);
        Assert.Equal("La cité", Assert.Single(lib.Search("gambino cite")).Title);
    }

    [Fact]
    public async Task TriParAlbumPuisPiste()
    {
        var d = TestAudio.TempDir();
        TestAudio.Tag(TestAudio.Wav(d, "1.wav"), "deux", "A", "Alb", 2020, 2);
        TestAudio.Tag(TestAudio.Wav(d, "2.wav"), "un", "A", "Alb", 2020, 1);
        using var lib = await Scanned(d);
        Assert.Equal(["un", "deux"], lib.Search("").Select(t => t.Title));
    }

    [Fact]
    public void AjoutFichierSeulEtPersistance()
    {
        var d = TestAudio.TempDir();
        var db = Path.Combine(d, "library.db");
        var a = TestAudio.Wav(d, "a.wav");
        using (var lib = new Library(db)) lib.AddFile(a);
        using var again = new Library(db);
        Assert.Equal(a, Assert.Single(again.Search("")).Path);
    }

    [Fact]
    public void CouvertureDuDossier()
    {
        var d = TestAudio.TempDir();
        var a = TestAudio.Wav(d, "a.wav");
        byte[] jpg = [0xFF, 0xD8, 1, 2, 3];
        File.WriteAllBytes(Path.Combine(d, "cover.jpg"), jpg);
        Assert.Equal(jpg, Covers.For(a));
    }
}
