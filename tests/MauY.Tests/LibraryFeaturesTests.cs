using MauY.App;
using MauY.Core;

namespace MauY.Tests;

public sealed class LibraryFeaturesTests : IDisposable
{
    readonly string dir = TestAudio.TempDir();
    readonly FakeEngine engine = new();
    readonly Library library;
    readonly string db;

    public LibraryFeaturesTests()
    {
        var music = Path.Combine(dir, "m");
        db = Path.Combine(dir, "library.db");
        Make(music, "a.wav", "Alpha", "Ana", "Un", "Jazz", 1);
        Make(music, "b.wav", "Bravo", "Ana", "Deux", "Jazz", 2);
        Make(music, "c.wav", "Charlie", "Bob", "Trois", "Rap", 3);
        library = new Library(db);
        library.AddFolder(music);
        library.ScanAsync().Wait();
    }

    static void Make(string folder, string file, string title, string artist, string album, string genre, uint n)
    {
        var p = TestAudio.Wav(folder, file);
        TestAudio.Tag(p, title, artist, album, 2020 + n, n);
        using var f = TagLib.File.Create(p);
        f.Tag.Genres = [genre];
        f.Save();
    }

    MainViewModel New() => new(engine, library, db);
    static Track Find(MainViewModel vm, string title) => vm.Visible.Single(t => t.Title == title);
    static string[] Titles(MainViewModel vm) => vm.Visible.Select(t => t.Title).Order().ToArray();

    [Fact]
    public void LesFiltresSEnchainent()
    {
        var vm = New();
        Assert.Equal(["Jazz", "Rap"], vm.Genres);
        vm.FilterGenre = "Jazz";
        Assert.Equal(["Ana"], vm.Artists);
        Assert.Equal(["Deux", "Un"], vm.Albums);
        vm.FilterAlbum = "Un";
        Assert.Equal(["Alpha"], Titles(vm));
        vm.FilterGenre = "Rap";   // l'album choisi n'existe plus ici : il est oublié
        Assert.Null(vm.FilterAlbum);
        Assert.Equal(["Charlie"], Titles(vm));
        vm.ClearFilters();
        Assert.Equal(3, vm.Visible.Count);
    }

    [Fact]
    public void UneEcouteCompteQuandLeTitreVaAuBout()
    {
        var vm = New();
        vm.Play(Find(vm, "Alpha"));
        engine.Finish();                 // Alpha finit, Bravo enchaîne
        vm.Next();                       // Bravo est passé à la main
        engine.Finish();                 // Charlie finit
        Assert.Equal([1, 0, 1], new[] { "Alpha", "Bravo", "Charlie" }.Select(t => library.Search("titre:" + t)[0].Plays));
    }

    [Fact]
    public void LaNoteSAffichePartout()
    {
        var vm = New();
        vm.Play(Find(vm, "Alpha"));
        vm.Enqueue(Find(vm, "Charlie"));
        vm.Rate(Find(vm, "Charlie"), 4);
        var row = vm.Rows.Single(r => r.Track.Title == "Charlie");
        Assert.Equal("★★★★", row.Stars);
        Assert.Equal("1", row.QueueLabel);   // la file survit au changement de note
    }

    [Fact]
    public void UneListeAutomatiqueSuitLaBibliotheque()
    {
        var vm = New();
        var id = vm.CreatePlaylist("Favoris", "note:>=4");
        vm.ShowPlaylist(id);
        Assert.Empty(vm.Visible);
        Assert.True(vm.IsAutomatic);
        vm.ShowPlaylist(null);
        vm.Rate(Find(vm, "Bravo"), 5);
        vm.ShowPlaylist(id);
        Assert.Equal(["Bravo"], Titles(vm));
        vm.AddToPlaylist(id, Find(vm, "Bravo"));   // sans effet sur une liste automatique
        vm.RemoveFromPlaylist(0);
        Assert.Equal(["Bravo"], Titles(vm));
    }

    [Fact]
    public void LEgaliseurEtLeCrossfeedSontSignalesEtMemorises()
    {
        var vm = New();
        vm.Play(Find(vm, "Alpha"));
        engine.Output = new(true, 44100, 44100, "s16", "s32", 2, 2);
        Assert.Equal("", vm.IntactReason);
        vm.SetEqualizer([0, 0, 3, 0, 0, 0, 0, 0, 0, 0]);
        Assert.Equal("Égaliseur activé", vm.IntactReason);
        vm.SetEqualizer(new double[10]);
        vm.Crossfeed = true;
        Assert.Equal("Crossfeed activé", vm.IntactReason);

        engine.Crossfeed = false;
        vm.SetEqualizer([0, 0, 3, 0, 0, 0, 0, 0, 0, 0]);
        engine.Equalizer = new double[10];
        New();
        Assert.Equal(3, engine.Equalizer[2]);
        Assert.True(engine.Crossfeed);
    }

    [Fact]
    public void ModifierLeTitreEnCoursLeRepreudAuMemeEndroit()
    {
        var vm = New();
        vm.Play(Find(vm, "Alpha"));
        engine.Position = 0.4;
        var errors = vm.EditTags([Find(vm, "Alpha")], new TagChanges(Title: "Aleph"));
        Assert.Empty(errors);
        Assert.Equal("Aleph", vm.Playing!.Title);
        Assert.Equal((0.4, false), (engine.StartedAt, engine.Paused));
        Assert.Single(vm.Visible, t => t.Title == "Aleph");
    }

    public void Dispose() => library.Dispose();
}
