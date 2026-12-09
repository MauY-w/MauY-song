namespace MauY.Core;

/// <summary>Tirage « Mon mix » : les titres aimés et souvent écoutés reviennent plus souvent.</summary>
public static class Mix
{
    public static IReadOnlyList<Track> Build(IReadOnlyList<Track> library, int count = 40, Random? random = null)
    {
        var rng = random ?? Random.Shared;
        static double Weight(Track t) => t.Rating switch
        {
            1 or 2 => 0.1,
            _ => 1 + t.Rating * t.Rating * 0.6 + Math.Min(t.Plays, 10) * 0.3,
        };
        // Tirage pondéré sans remise : la plus grande clé u^(1/poids) gagne.
        var picked = library.OrderByDescending(t => Math.Pow(rng.NextDouble(), 1 / Weight(t))).Take(count).ToList();

        var mix = new List<Track>(picked.Count);
        while (picked.Count > 0)
        {
            // L'artiste qui a le plus de titres restants passe d'abord s'il le faut, pour ne pas finir en bloc.
            var last = mix.Count > 0 ? mix[^1].Artist : null;
            var left = picked.GroupBy(t => t.Artist).ToDictionary(g => g.Key, g => g.Count());
            var next = picked.FindIndex(t => t.Artist != last && left[t.Artist] * 2 > picked.Count);
            if (next < 0) next = picked.FindIndex(t => t.Artist != last);
            if (next < 0) next = 0;
            mix.Add(picked[next]);
            picked.RemoveAt(next);
        }
        return mix;
    }
}
