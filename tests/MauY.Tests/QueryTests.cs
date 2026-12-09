using MauY.Core;

namespace MauY.Tests;

public class QueryTests
{
    static readonly Track T = new("p", "La cité", "Gambino La MG", "Gambino La MG", "Gambinerie", 2023, 1, 6,
        TimeSpan.Zero, "FLAC", 800, 44100, 0, Genre: "Rap français", Rating: 4, Plays: 7);

    [Theory]
    [InlineData("", true)]
    [InlineData("cite gambino", true)]
    [InlineData("artiste:gambino", true)]
    [InlineData("artiste:\"la mg\" titre:cite", true)]
    [InlineData("titre:gambino", false)]
    [InlineData("genre:francais", true)]
    [InlineData("format:flac", true)]
    [InlineData("annee:2023", true)]
    [InlineData("annee:>2023", false)]
    [InlineData("annee:>=2023", true)]
    [InlineData("note:>=4 ecoutes:<10", true)]
    [InlineData("ecoutes:0", false)]
    [InlineData("annee:abc", false)]
    [InlineData("inconnu:x", false)]
    public void FiltreComme(string query, bool expected) => Assert.Equal(expected, TrackQuery.Compile(query)(T));

    [Fact]
    public async Task GenreNotesEtEcoutesSurviventAuRescanEtALaReouverture()
    {
        var dir = TestAudio.TempDir();
        var db = Path.Combine(dir, "library.db");
        var a = TestAudio.Wav(Path.Combine(dir, "m"), "a.wav");
        using (var f = TagLib.File.Create(a)) { f.Tag.Genres = ["Jazz"]; f.Save(); }
        using (var lib = new Library(db))
        {
            lib.AddFolder(Path.Combine(dir, "m"));
            await lib.ScanAsync();
            lib.SetRating(a, 5);
            lib.AddPlay(a);
            lib.AddPlay(a);
            File.SetLastWriteTimeUtc(a, DateTime.UtcNow.AddMinutes(1));
            await lib.ScanAsync();
        }
        using var again = new Library(db);
        var t = Assert.Single(again.Search("genre:jazz note:5 ecoutes:2"));
        Assert.Equal(("Jazz", 5, 2), (t.Genre, t.Rating, t.Plays));
    }

    [Fact]
    public void UneBaseDeLaVersionPrecedenteEstMiseAJour()
    {
        var db = Path.Combine(TestAudio.TempDir(), "library.db");
        using (var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={db};Pooling=False"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "CREATE TABLE tracks(path TEXT PRIMARY KEY, title TEXT, artist TEXT, albumartist TEXT, album TEXT," +
                "year INT, disc INT, number INT, duration INT, codec TEXT, bitrate INT, samplerate INT, modified INT, search TEXT);" +
                "INSERT INTO tracks VALUES('p','t','a','a','al',0,0,0,0,'WAV',0,0,123,'t a al');" +
                "CREATE TABLE playlists(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT);" +
                "INSERT INTO playlists(name) VALUES('ancienne');";
            cmd.ExecuteNonQuery();
        }
        using var lib = new Library(db);
        var track = Assert.Single(lib.Search(""));
        Assert.Equal("", track.Genre);
        Assert.Equal(0, track.ModifiedTicks);   // sera relu au prochain scan pour trouver le genre
        using var playlists = new Playlists(db);
        Assert.Null(playlists.Query(Assert.Single(playlists.All()).Id));
    }

    [Fact]
    public void UneListeAutomatiqueGardeSaRecherche()
    {
        var db = Path.Combine(TestAudio.TempDir(), "library.db");
        using var p = new Playlists(db);
        var id = p.Create("Favoris", "note:>=4");
        Assert.Equal("note:>=4", p.Query(id));
    }
}
