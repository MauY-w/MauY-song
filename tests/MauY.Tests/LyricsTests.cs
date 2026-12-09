using System.Net;
using System.Net.Http;
using MauY.Core;

namespace MauY.Tests;

public sealed class LyricsTests
{
    readonly string dir = TestAudio.TempDir();

    [Fact]
    public void LitUnLrcDansLOrdreAvecPlusieursReperesEtDecalage()
    {
        var l = Lyrics.Parse("[ar:X]\n[offset:+500]\n[00:10.50][01:00]Refrain\n[00:05.00]Début\n", "fichier")!;
        Assert.True(l.Synced);
        Assert.Equal(["Début", "Refrain", "Refrain"], l.Lines.Select(x => x.Text));
        // Un décalage positif fait apparaître les paroles plus tôt.
        Assert.Equal(TimeSpan.FromSeconds(4.5), l.Lines[0].Time);
        Assert.Equal(-1, l.IndexAt(TimeSpan.FromSeconds(4)));
        Assert.Equal(0, l.IndexAt(TimeSpan.FromSeconds(4.5)));
        Assert.Equal(1, l.IndexAt(TimeSpan.FromSeconds(30)));
        Assert.Equal(2, l.IndexAt(TimeSpan.FromSeconds(999)));
    }

    [Fact]
    public void TexteSansRepereResteLisibleSansSynchro()
    {
        var l = Lyrics.Parse("un\r\n\r\ndeux", "tag")!;
        Assert.False(l.Synced);
        Assert.Equal(["un", "", "deux"], l.Lines.Select(x => x.Text));
        Assert.Equal(-1, l.IndexAt(TimeSpan.FromSeconds(10)));
        Assert.Null(Lyrics.Parse("  \n ", "tag"));
    }

    [Fact]
    public void LeFichierLrcVoisinPasseAvantLeTag()
    {
        var song = TestAudio.Wav(dir, "a.wav");
        Assert.Null(Lyrics.Local(song));
        using (var f = TagLib.File.Create(song)) { f.Tag.Lyrics = "du tag"; f.Save(); }
        Assert.Equal("du tag", Lyrics.Local(song)!.Lines[0].Text);
        File.WriteAllText(Path.Combine(dir, "a.lrc"), "[00:01.00]été", System.Text.Encoding.Latin1);
        Assert.Equal("été", Lyrics.Local(song)!.Lines[0].Text);
    }

    static Track Song(string artist = "Daft Punk", string album = "Album inconnu") =>
        new("x.flac", "One More Time", artist, artist, album, 0, 1, 1, TimeSpan.FromSeconds(320), "FLAC", 900, 44100, 0);

    sealed class Web(HttpStatusCode code, string body) : HttpMessageHandler
    {
        public readonly List<string> Asked = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Asked.Add(r.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body) });
        }
    }

    [Fact]
    public async Task EnLigneGardeLaReponseEtNEnvoiePasLesInconnus()
    {
        var web = new Web(HttpStatusCode.OK, """{"syncedLyrics":"[00:02.00]hey","plainLyrics":"hey"}""");
        var online = new OnlineLyrics(Path.Combine(dir, "paroles"), web);
        var l = await online.FindAsync(Song());
        Assert.True(l!.Synced);
        var url = Assert.Single(web.Asked);
        Assert.StartsWith("https://lrclib.net/api/get?", url);
        Assert.Contains("artist_name=Daft%20Punk", url);
        Assert.Contains("duration=320", url);
        Assert.DoesNotContain("album_name", url);
        Assert.NotNull(await online.FindAsync(Song()));
        Assert.Single(web.Asked); // la seconde fois : le cache

        Assert.Null(await online.FindAsync(Song(artist: "Artiste inconnu")));
        Assert.Single(web.Asked);
    }

    [Fact]
    public async Task RienTrouveOuPanneRendNull()
    {
        Assert.Null(await new OnlineLyrics(dir, new Web(HttpStatusCode.NotFound, "{}")).FindAsync(Song()));
        Assert.Null(await new OnlineLyrics(dir, new Web(HttpStatusCode.OK, "pas du json")).FindAsync(Song()));
    }
}
