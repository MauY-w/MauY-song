using System.Text.RegularExpressions;

namespace MauY.Core;

/// <summary>La recherche : des mots libres, ou des champs (« artiste:x annee:&gt;2020 note:&gt;=4 »).</summary>
public static partial class TrackQuery
{
    // champ:"plusieurs mots" | champ:valeur | "plusieurs mots" | mot
    [GeneratedRegex("""(?:(\p{L}+):)?(?:"([^"]*)"?|(\S+))""")]
    private static partial Regex Terms();

    public static Func<Track, bool> Compile(string query)
    {
        var tests = Terms().Matches(query).Select(m =>
            One(Library.Normalize(m.Groups[1].Value), m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value)).ToList();
        return t => tests.All(test => test(t));
    }

    static Func<Track, bool> One(string field, string value)
    {
        var text = Library.Normalize(value);
        bool Has(string s) => Library.Normalize(s).Contains(text, StringComparison.Ordinal);
        return field switch
        {
            "" => t => Has($"{t.Title} {t.Artist} {t.AlbumArtist} {t.Album}"),
            "titre" or "title" => t => Has(t.Title),
            "artiste" or "artist" => t => Has(t.Artist) || Has(t.AlbumArtist),
            "album" => t => Has(t.Album),
            "genre" => t => Has(t.Genre),
            "format" => t => Has(t.Codec),
            "annee" or "year" => Number(value, t => t.Year),
            "note" or "rating" => Number(value, t => t.Rating),
            "ecoutes" or "plays" => Number(value, t => t.Plays),
            _ => _ => false,
        };
    }

    static Func<Track, bool> Number(string value, Func<Track, int> read)
    {
        var digits = value.TrimStart('<', '>', '=');
        var op = value[..(value.Length - digits.Length)];
        if (!int.TryParse(digits, out var n)) return _ => false;
        return op switch
        {
            ">" => t => read(t) > n,
            ">=" => t => read(t) >= n,
            "<" => t => read(t) < n,
            "<=" => t => read(t) <= n,
            "" or "=" => t => read(t) == n,
            _ => _ => false,
        };
    }
}
