using MauY.Core;

namespace MauY.Tests;

public sealed class PlaylistImportTests
{
    readonly string dir = TestAudio.TempDir();

    string Write(string name, string text)
    {
        var p = Path.Combine(dir, name);
        File.WriteAllText(p, text);
        return p;
    }

    [Fact]
    public void LitLesPlaylistsDeSpotify()
    {
        var lists = PlaylistImport.Read(Write("Playlist1.json", """
            {"playlists":[
              {"name":"Été","items":[{"track":{"trackName":"One","artistName":"A","albumName":"X"}},{"track":null,"episode":{}}]},
              {"name":"Vide","items":[]}]}
            """));
        var one = Assert.Single(lists);
        Assert.Equal("Été", one.Name);
        Assert.Equal(new Wanted("A", "One", "X"), Assert.Single(one.Titles));

        var liked = Assert.Single(PlaylistImport.Read(Write("YourLibrary.json", """{"tracks":[{"artist":"B","album":"Y","track":"Two"}]}""")));
        Assert.Equal(new Wanted("B", "Two", "Y"), Assert.Single(liked.Titles));
    }

    [Fact]
    public void LitCsvTexteEtM3u()
    {
        var csv = Assert.Single(PlaylistImport.Read(Write("ma liste.csv",
            "\"Track URI\",\"Track Name\",\"Album Name\",\"Artist Name(s)\"\n\"u\",\"Hello, \"\"world\"\"\",\"Al\",\"A;B\"\n")));
        Assert.Equal("ma liste", csv.Name);
        Assert.Equal(new Wanted("A;B", "Hello, \"world\"", "Al"), Assert.Single(csv.Titles));

        var txt = Assert.Single(PlaylistImport.Read(Write("sc.txt", "Artiste - Un titre\n\n3. Autre – Deux\nSeulement un titre\n")));
        Assert.Equal([new Wanted("Artiste", "Un titre"), new Wanted("Autre", "Deux"), new Wanted("", "Seulement un titre")], txt.Titles);

        var m3u = Assert.Single(PlaylistImport.Read(Write("l.m3u8", "#EXTM3U\n#EXTINF:200,A - Un\nC:\\x\\un.mp3\n#EXTINF:-1,B - Deux\nd.mp3\n")));
        Assert.Equal([new Wanted("A", "Un"), new Wanted("B", "Deux")], m3u.Titles);
    }

    [Fact]
    public void RefuseUnFichierIllisibleAvecUnMessage()
    {
        Assert.Throws<InvalidDataException>(() => PlaylistImport.Read(Write("x.json", "pas du json")));
        Assert.Throws<InvalidDataException>(() => PlaylistImport.Read(Write("y.json", """{"autre":1}""")));
        Assert.Throws<InvalidDataException>(() => PlaylistImport.Read(Write("z.csv", "a,b\n1,2\n")));
    }

    static Track T(string path, string artist, string title, string album = "A", string codec = "MP3", int bitrate = 128) =>
        new(path, title, artist, artist, album, 0, 1, 1, TimeSpan.Zero, codec, bitrate, 44100, 0);

    [Fact]
    public void RetrouveMalgreAccentsInvitesEtRemaster()
    {
        var library = new[]
        {
            T("1", "Stromaé", "Alors on danse"),
            T("2", "Daft Punk feat. Pharrell", "Get Lucky (Radio Edit)"),
            T("3", "Queen", "Bohemian Rhapsody - Remastered 2011"),
            T("4", "Muse", "Uprising (Live)"),
        };
        var (found, missing) = PlaylistImport.Match(
        [
            new("Stromae", "alors on danse"), new("Daft Punk;Pharrell Williams", "Get Lucky - Radio Edit"),
            new("Queen", "Bohemian Rhapsody"), new("Muse", "Uprising"), new("Autre", "Alors on danse"),
        ], library);
        Assert.Equal(["1", "2", "3"], found.Select(t => t.Path));
        // Une version « live » n'est pas la version studio, et le même titre d'un autre artiste non plus.
        Assert.Equal(["Uprising", "Alors on danse"], missing.Select(w => w.Title));
    }

    [Fact]
    public void PrefereLeBonAlbumPuisLeSansPerte()
    {
        var library = new[]
        {
            T("mp3", "A", "Un", "Best of", "MP3", 320), T("flac", "A", "Un", "Best of", "FLAC", 900), T("album", "A", "Un", "Original"),
        };
        Assert.Equal("flac", PlaylistImport.Match([new("A", "Un")], library).Found.Single().Path);
        Assert.Equal("album", PlaylistImport.Match([new("A", "Un", "Original")], library).Found.Single().Path);
    }
}
