using MauY.Core;

namespace MauY.Tests;

public class PlayQueueTests
{
    public static Track T(string name, string album = "A") =>
        new(name, name, "x", "x", album, 0, 0, 0, TimeSpan.Zero, "WAV", 0, 44100, 0);

    static readonly Track a = T("a"), b = T("b"), c = T("c"), x = T("x"), y = T("y");

    static PlayQueue Started(PlayOrder order = PlayOrder.Normal)
    {
        var q = new PlayQueue { Order = order };
        q.Start([a, b, c], 0);
        return q;
    }

    [Fact]
    public void EnchaineLaListe()
    {
        var q = Started();
        Assert.Equal(b, q.Next());
        Assert.Equal(c, q.Next());
        Assert.Null(q.Next());
    }

    [Fact]
    public void LireEnsuiteAvantLaFile()
    {
        var q = Started();
        q.Enqueue(x);
        q.PlayNext(y);
        Assert.Equal(y, q.PeekNext());
        Assert.Equal([y, x, b], new[] { q.Next(), q.Next(), q.Next() });
    }

    [Fact]
    public void PositionDansLaFile()
    {
        var q = Started();
        q.Enqueue(x);
        q.PlayNext(y);
        Assert.Equal(1, q.QueuePosition(y));
        Assert.Equal(2, q.QueuePosition(x));
        Assert.Null(q.QueuePosition(b));
    }

    [Fact]
    public void RepeterLaListe()
    {
        var q = Started(PlayOrder.RepeatAll);
        q.Next(); q.Next();
        Assert.Equal(a, q.Next());
    }

    [Fact]
    public void RepeterLeTitre()
    {
        var q = Started(PlayOrder.RepeatOne);
        Assert.Equal(a, q.PeekNext());
        Assert.Equal(a, q.Next());
    }

    [Fact]
    public void AleatoireJoueChacunUneFois()
    {
        var list = Enumerable.Range(0, 20).Select(i => T("t" + i)).ToList();
        var q = new PlayQueue { Order = PlayOrder.ShuffleTracks };
        q.Start(list, 5);
        var seen = new List<Track> { q.Current! };
        while (q.Next() is { } t) seen.Add(t);
        Assert.Equal(20, seen.Distinct().Count());
        Assert.Equal(20, seen.Count);
        Assert.NotEqual(list.Skip(5).Concat(list.Take(5)), seen);
    }

    [Fact]
    public void AleatoireAlbumsGardeLOrdreDansLAlbum()
    {
        var list = new[] { "A", "B", "C", "D" }
            .SelectMany(al => Enumerable.Range(1, 3).Select(i => T(al + i, al))).ToList();
        var q = new PlayQueue { Order = PlayOrder.ShuffleAlbums };
        q.Start(list, 0);
        var seen = new List<string> { q.Current!.Title };
        while (q.Next() is { } t) seen.Add(t.Title);
        Assert.Equal(12, seen.Distinct().Count());
        foreach (var chunk in seen.Chunk(3))
            Assert.Equal([chunk[0][..1] + 1, chunk[0][..1] + 2, chunk[0][..1] + 3], chunk);
    }

    [Fact]
    public void StopApresCourant()
    {
        var q = Started();
        q.StopAfterCurrent = true;
        Assert.Null(q.PeekNext());
        Assert.Null(q.Next());
        Assert.Equal(a, q.Current);
    }

    [Fact]
    public void LeBoutonSuivantPasseOutreRepeterUnEtStop()
    {
        var q = Started(PlayOrder.RepeatOne);
        q.StopAfterCurrent = true;
        Assert.Equal(b, q.Next(userRequested: true));
        Assert.False(q.StopAfterCurrent);
    }

    [Fact]
    public void Precedent()
    {
        var q = Started();
        q.Next();
        Assert.Equal(a, q.Previous());
        Assert.Equal(b, q.Next());
    }

    [Fact]
    public void ChangerLOrdreEnCoursDeLecture()
    {
        var q = Started(PlayOrder.ShuffleTracks);
        q.Order = PlayOrder.Normal;
        Assert.Equal(b, q.Next());
    }
}
