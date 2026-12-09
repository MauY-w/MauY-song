using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MauY.Core;

public sealed record LyricLine(TimeSpan? Time, string Text);

/// <summary>Paroles d'un titre, synchronisées ligne par ligne quand le texte porte des repères LRC.</summary>
public sealed partial record Lyrics(IReadOnlyList<LyricLine> Lines, bool Synced, string Source)
{
    [GeneratedRegex(@"\[(\d{1,3}):(\d{1,2}(?:[.:]\d{1,3})?)\]")]
    private static partial Regex Stamp();

    [GeneratedRegex(@"^\s*\[offset:\s*([+-]?\d+)\s*\]", RegexOptions.IgnoreCase)]
    private static partial Regex Offset();

    [GeneratedRegex(@"^\s*\[(ar|ti|al|au|by|length|re|ve|la|offset):[^\]]*\]\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Header();

    [GeneratedRegex(@"<\d{1,3}:\d{1,2}(?:[.:]\d{1,3})?>")]
    private static partial Regex WordStamp();

    public static Lyrics? Parse(string text, string source)
    {
        var plain = new List<LyricLine>();
        var timed = new List<LyricLine>();
        double offset = 0;
        foreach (var raw in text.TrimStart('﻿').ReplaceLineEndings("\n").Split('\n'))
        {
            if (Offset().Match(raw) is { Success: true } o) offset = double.Parse(o.Groups[1].Value, CultureInfo.InvariantCulture);
            if (Header().IsMatch(raw)) continue;
            var stamps = Stamp().Matches(raw);
            var words = WordStamp().Replace(Stamp().Replace(raw, ""), "").Trim();
            if (stamps.Count == 0) { plain.Add(new(null, words)); continue; }
            foreach (Match m in stamps)
            {
                var seconds = int.Parse(m.Groups[1].Value) * 60
                    + double.Parse(m.Groups[2].Value.Replace(':', '.'), CultureInfo.InvariantCulture);
                timed.Add(new(TimeSpan.FromSeconds(seconds), words));
            }
        }
        if (timed.Count > 0)
        {
            var shift = TimeSpan.FromMilliseconds(offset);
            return new(timed.Select(l => l with { Time = l.Time > shift ? l.Time - shift : TimeSpan.Zero })
                .OrderBy(l => l.Time).ToList(), true, source);
        }
        return plain.All(l => l.Text.Length == 0) ? null : new(plain, false, source);
    }

    /// <summary>Ligne chantée à cet instant ; -1 avant la première ou sans synchronisation.</summary>
    public int IndexAt(TimeSpan position)
    {
        if (!Synced) return -1;
        var index = -1;
        for (int i = 0; i < Lines.Count && Lines[i].Time <= position; i++) index = i;
        return index;
    }

    /// <summary>Fichier .lrc à côté du titre, sinon le tag « paroles ».</summary>
    public static Lyrics? Local(string trackPath)
    {
        try
        {
            var lrc = Path.ChangeExtension(trackPath, ".lrc");
            if (File.Exists(lrc) && Parse(Decode(File.ReadAllBytes(lrc)), "fichier .lrc") is { } beside) return beside;
            using var f = TagLib.File.Create(trackPath);
            return f.Tag.Lyrics is { Length: > 0 } tag ? Parse(tag, "tag du fichier") : null;
        }
        catch (Exception) { return null; }
    }

    // Beaucoup de .lrc anciens ne sont pas en UTF-8.
    static string Decode(byte[] bytes)
    {
        if (bytes is [0xFF, 0xFE, ..]) return Encoding.Unicode.GetString(bytes);
        try { return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes); }
        catch (DecoderFallbackException) { return Encoding.Latin1.GetString(bytes); }
    }
}
