using MauY.Core;

namespace MauY.Tests;

public class PersistenceTests
{
    static string Db() => Path.Combine(TestAudio.TempDir(), "library.db");

    [Fact]
    public void PlaylistConserveOrdre()
    {
        var db = Db();
        long id;
        using (var p = new Playlists(db))
        {
            id = p.Create("Soirée");
            p.SetTracks(id, ["b", "a"]);
            p.Rename(id, "Nuit");
        }
        using var again = new Playlists(db);
        Assert.Equal((id, "Nuit"), Assert.Single(again.All()));
        Assert.Equal(["b", "a"], again.Tracks(id));
        again.Delete(id);
        Assert.Empty(again.All());
        Assert.Empty(again.Tracks(id));
    }

    [Fact]
    public void ReglagesParDefautEtRelus()
    {
        var db = Db();
        var s = Settings.Load(db);
        Assert.False(s.Exclusive);
        Assert.False(s.ReplayGain);
        Assert.Equal(100, s.Volume);
        var changed = s with { Exclusive = true, Volume = 42, Order = PlayOrder.ShuffleAlbums, LastPath = "é.flac", LastPosition = 12.5 };
        changed.Save(db);
        Assert.Equal(changed, Settings.Load(db));
    }

    [Fact]
    public async Task SurveillanceAjouteUnNouveauFichier()
    {
        var dir = TestAudio.TempDir();
        using var lib = new Library(Db());
        lib.AddFolder(dir);
        var found = new TaskCompletionSource();
        lib.Changed += () => found.TrySetResult();
        using var watcher = new FolderWatcher(lib);
        TestAudio.Wav(dir, "nouveau.wav");
        await found.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Single(lib.Search("nouveau"));
    }
}
