using System.Text.RegularExpressions;
using System.Xml.Linq;
using MauY.App;
using MauY.Core;

namespace MauY.Tests;

public class LanguageTests
{
    static string App()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(dir.FullName, "src", "MauY.App"))) dir = dir.Parent!;
        return Path.Combine(dir.FullName, "src", "MauY.App");
    }

    [Fact]
    public void ChaqueTexteDuCodeAUneTraduction()
    {
        var used = Directory.GetFiles(App(), "*.cs")
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"L\.(?:T|F)\(""((?:[^""\\]|\\.)*)""").Select(m => Regex.Unescape(m.Groups[1].Value)))
            .ToList();
        Assert.True(used.Count > 80, $"seulement {used.Count} textes passent par L");
        Assert.Empty(used.Where(text => !L.Knows(text)).Distinct());
    }

    [Fact]
    public void ChaqueTexteDuXamlAUneTraduction()
    {
        var texts = XDocument.Load(Path.Combine(App(), "MainWindow.xaml")).Descendants()
            .SelectMany(e => e.Attributes()
                .Where(a => a.Name.LocalName is "Content" or "ToolTip" or "Header" or "Text")
                .Select(a => a.Value))
            // Pas les liaisons, ni les icônes (un seul caractère), ni le nom de l'application.
            .Where(v => v.Length > 1 && !v.StartsWith('{') && v != "MauY-song" && v != "0:00" && v != "GitHub");
        Assert.Empty(texts.Where(text => !L.Knows(text)));
    }

    [Fact]
    public void TraduitAussiLesMessagesConstruitsAilleurs()
    {
        Assert.Equal("Cannot play: a.flac", L.ToEnglish("Lecture impossible : a.flac"));
        Assert.Equal("Resampling 44100 → 48000 Hz", L.ToEnglish("Rééchantillonnage 44100 → 48000 Hz"));
        Assert.Equal("Daft Punk", L.ToEnglish("Daft Punk"));   // les données restent telles quelles
    }

    [Fact]
    public void LaRechercheComprendAussiLesChampsAnglais()
    {
        var t = new Track("x", "One", "Muse", "Muse", "A", 2009, 1, 1, TimeSpan.Zero, "FLAC", 0, 0, 0, "Rock", 4, 2);
        Assert.True(TrackQuery.Compile("title:one artist:muse year:>2000 rating:>=4 plays:2")(t));
    }
}
