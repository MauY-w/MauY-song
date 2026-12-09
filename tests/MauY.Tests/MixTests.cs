using MauY.Core;

namespace MauY.Tests;

public sealed class MixTests
{
    static Track T(int i, string artist, int rating = 0, int plays = 0) =>
        new($"{i}.flac", $"T{i}", artist, artist, "A", 0, 1, i, TimeSpan.Zero, "FLAC", 0, 0, 0, "", rating, plays);

    [Fact]
    public void PrendAuPlusLeNombreDemandeSansDoublon()
    {
        var all = Enumerable.Range(0, 100).Select(i => T(i, "a" + i % 10)).ToList();
        var mix = Mix.Build(all, 40, new Random(1));
        Assert.Equal(40, mix.Distinct().Count());
        Assert.Equal(3, Mix.Build(all.Take(3).ToList(), 40, new Random(1)).Count);
        Assert.Empty(Mix.Build([], 40, new Random(1)));
    }

    [Fact]
    public void LesTitresBienNotesSortentBienPlusSouvent()
    {
        var all = Enumerable.Range(0, 100).Select(i => T(i, "a" + i, rating: i < 10 ? 5 : i < 20 ? 1 : 0)).ToList();
        var rng = new Random(2);
        var picks = Enumerable.Range(0, 200).SelectMany(_ => Mix.Build(all, 10, rng)).ToList();
        var loved = picks.Count(t => t.Rating == 5);
        var disliked = picks.Count(t => t.Rating == 1);
        Assert.True(loved > 800, $"{loved}");
        Assert.True(disliked < 100, $"{disliked}");
    }

    [Fact]
    public void EviteDeuxTitresDeSuiteDuMemeArtiste()
    {
        var all = Enumerable.Range(0, 30).Select(i => T(i, "a" + i % 3)).ToList();
        var mix = Mix.Build(all, 30, new Random(3));
        var repeats = mix.Zip(mix.Skip(1)).Count(p => p.First.Artist == p.Second.Artist);
        Assert.True(repeats <= 1, $"{repeats}");
    }
}
