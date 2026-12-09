using System.Text.Json;

namespace MauY.Core;

public record Settings(
    bool Exclusive = false, double Volume = 100, string Device = "auto", bool ReplayGain = false,
    PlayOrder Order = PlayOrder.Normal, string? Background = null, double Dim = 0.65,
    string? LastPath = null, double LastPosition = 0, string? Equalizer = null, bool Crossfeed = false,
    bool OnlineLyrics = false, long? MixPlaylist = null,
    string Language = "fr", double Opacity = 1, double MiniOpacity = 1, double LyricsOpacity = 1,
    bool Discord = true, bool DiscordCovers = true, bool AutoUpdate = true, string? InstalledBuild = null)
{
    const string Table = "CREATE TABLE IF NOT EXISTS settings(id INT PRIMARY KEY, json TEXT)";

    public static Settings Load(string dbPath)
    {
        using var db = Database.Open(dbPath);
        db.Run(Table);
        var json = db.Query("SELECT json FROM settings", r => r.GetString(0)).FirstOrDefault();
        try { return json is null ? new Settings() : JsonSerializer.Deserialize<Settings>(json) ?? new Settings(); }
        catch (JsonException) { return new Settings(); }
    }

    public void Save(string dbPath)
    {
        using var db = Database.Open(dbPath);
        db.Run(Table);
        db.Run("INSERT OR REPLACE INTO settings VALUES(1,@p0)", JsonSerializer.Serialize(this));
    }
}
