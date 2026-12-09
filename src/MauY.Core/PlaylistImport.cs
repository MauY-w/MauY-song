using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MauY.Core;

/// <summary>Un titre voulu, tel qu'écrit dans la liste importée.</summary>
public sealed record Wanted(string Artist, string Title, string Album = "");

public sealed record ImportedList(string Name, IReadOnlyList<Wanted> Titles);

/// <summary>Lit une liste de titres (Spotify, CSV, texte, M3U) et la retrouve dans la bibliothèque.</summary>
public static partial class PlaylistImport
{
    public static IReadOnlyList<ImportedList> Read(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        var text = File.ReadAllText(path);
        var lists = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".json" => Json(name, text),
            ".csv" => [new(name, Csv(text))],
            ".m3u" or ".m3u8" => [new(name, M3u(text))],
            _ => [new(name, Lines(text))],
        };
        var kept = lists.Where(l => l.Titles.Count > 0).ToList();
        return kept.Count > 0 ? kept : throw new InvalidDataException("Aucun titre trouvé dans ce fichier.");
    }

    // « Playlist1.json » ou « YourLibrary.json » des données personnelles Spotify.
    static List<ImportedList> Json(string name, string text)
    {
        static string Text(JsonElement e, string property) =>
            e.ValueKind == JsonValueKind.Object && e.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        static IEnumerable<JsonElement> Array(JsonElement e, string property) =>
            e.ValueKind == JsonValueKind.Object && e.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : [];

        try
        {
            using var doc = JsonDocument.Parse(text);
            var lists = Array(doc.RootElement, "playlists").Select(p => new ImportedList(
                Text(p, "name") is { Length: > 0 } n ? n : name,
                Array(p, "items")
                    .Select(i => i.TryGetProperty("track", out var t) ? t : default)
                    .Select(t => new Wanted(Text(t, "artistName"), Text(t, "trackName"), Text(t, "albumName")))
                    .Where(w => w.Title.Length > 0).ToList())).ToList();
            var liked = Array(doc.RootElement, "tracks")
                .Select(t => new Wanted(Text(t, "artist"), Text(t, "track"), Text(t, "album")))
                .Where(w => w.Title.Length > 0).ToList();
            if (liked.Count > 0) lists.Add(new("Titres likés", liked));
            return lists;
        }
        catch (JsonException e) { throw new InvalidDataException("Ce fichier JSON est illisible.", e); }
    }

    static List<Wanted> Csv(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        var separator = text.Split('\n')[0] is var head && head.Count(c => c == ';') > head.Count(c => c == ',') ? ';' : ',';
        for (int i = 0; i <= text.Length; i++)
        {
            var c = i < text.Length ? text[i] : '\n';
            if (quoted)
            {
                if (c != '"') cell.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else quoted = false;
            }
            else if (c == '"') quoted = true;
            else if (c == separator) { row.Add(cell.ToString()); cell.Clear(); }
            else if (c == '\n')
            {
                row.Add(cell.ToString().TrimEnd('\r'));
                cell.Clear();
                if (row.Any(v => v.Length > 0)) rows.Add(row);
                row = [];
            }
            else cell.Append(c);
        }

        int Column(params string[] names) =>
            rows.Count == 0 ? -1 : rows[0].FindIndex(h => names.Contains(h.Trim().TrimStart('﻿').ToLowerInvariant()));
        int title = Column("track name", "title", "titre", "name"),
            artist = Column("artist name(s)", "artist name", "artist", "artiste"),
            album = Column("album name", "album");
        if (title < 0) throw new InvalidDataException("Ce CSV n'a pas de colonne « Track Name » ou « Titre ».");
        static string At(List<string> r, int i) => i >= 0 && i < r.Count ? r[i].Trim() : "";
        return rows.Skip(1).Select(r => new Wanted(At(r, artist), At(r, title), At(r, album))).Where(w => w.Title.Length > 0).ToList();
    }

    [GeneratedRegex(@"^\s*\d{1,4}[.)]\s+")]
    private static partial Regex Numbering();

    // « Artiste - Titre » ; sans tiret, la ligne entière est le titre.
    static Wanted Line(string line)
    {
        var parts = Numbering().Replace(line.Trim(), "").Split([" - ", " – ", " — "], 2, StringSplitOptions.TrimEntries);
        return parts.Length == 2 ? new(parts[0], parts[1]) : new("", parts[0]);
    }

    static List<Wanted> Lines(string text) =>
        text.Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)).Select(Line).ToList();

    static List<Wanted> M3u(string text)
    {
        var titles = new List<Wanted>();
        var described = false;
        foreach (var line in text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0))
        {
            if (line.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase) && line.IndexOf(',') is var comma and > 0)
            {
                titles.Add(Line(line[(comma + 1)..]));
                described = true;
            }
            else if (!line.StartsWith('#'))
            {
                if (!described) titles.Add(Line(Path.GetFileNameWithoutExtension(line)));
                described = false;
            }
        }
        return titles;
    }

    // ---------- Correspondance ----------

    [GeneratedRegex(@"[\(\[]\s*(feat|ft|featuring|with|avec)\b[^\)\]]*[\)\]]|\s(feat|ft|featuring)\b\.?.*$")]
    private static partial Regex Guests();

    [GeneratedRegex(@"[\(\[][^\)\]]*remaster[^\)\]]*[\)\]]|\s-\s[^-]*remaster.*$")]
    private static partial Regex Remaster();

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex Punctuation();

    [GeneratedRegex(@";|,|&|/|\s(feat|ft|featuring|x|et|and)\b\.?\s")]
    private static partial Regex Several();

    // Les mentions « live » ou « remix » restent : ce sont d'autres versions.
    static string TitleKey(string title) =>
        Punctuation().Replace(Remaster().Replace(Guests().Replace(Library.Normalize(title), ""), ""), " ").Trim();

    static HashSet<string> Names(string artist) =>
        Several().Split(Library.Normalize(artist)).Select(a => Punctuation().Replace(a, " ").Trim())
            .Where(a => a.Length > 1 && a is not ("feat" or "ft" or "featuring" or "x" or "et" or "and")).ToHashSet();

    public static (IReadOnlyList<Track> Found, IReadOnlyList<Wanted> Missing) Match(
        IReadOnlyList<Wanted> wanted, IReadOnlyList<Track> library)
    {
        var byTitle = library.ToLookup(t => TitleKey(t.Title));
        var found = new List<Track>();
        var missing = new List<Wanted>();
        var taken = new HashSet<string>();
        foreach (var w in wanted)
        {
            var artists = Names(w.Artist);
            var candidates = byTitle[TitleKey(w.Title)]
                .Where(t => artists.Count == 0 || artists.Overlaps(Names(t.Artist)) || artists.Overlaps(Names(t.AlbumArtist)))
                .ToList();
            // Sans artiste, un titre porté par plusieurs artistes est trop ambigu.
            if (artists.Count == 0 && candidates.Select(t => Library.Normalize(t.Artist)).Distinct().Count() > 1) candidates = [];
            var best = candidates
                .OrderByDescending(t => w.Album.Length > 0 && TitleKey(t.Album) == TitleKey(w.Album))
                .ThenByDescending(t => t.Codec is "FLAC" or "ALAC" or "WAV" or "AIFF" or "APE" or "WV")
                .ThenByDescending(t => t.Bitrate)
                .FirstOrDefault();
            if (best is null) missing.Add(w);
            else if (taken.Add(best.Path)) found.Add(best);
        }
        return (found, missing);
    }
}
