using System.IO.Compression;
using System.Net.Http;
using System.IO.Pipes;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MauY.Core;

namespace MauY.Tests;

public class UpdateAndDiscordTests
{
    sealed class Canned(Func<string, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(answer(request.RequestUri!.ToString()));
    }

    const string Url = "https://github.com/MauY-w/MauY-song/releases/download/v1.0/MauY-song-1.0-win-x64.zip";

    static string Release(string url, string digest) => JsonSerializer.Serialize(new
    {
        assets = new[] { new { browser_download_url = url, digest, size = 1234, updated_at = "2026-12-09T10:00:00Z" } },
    });

    static HttpResponseMessage Ok(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text) };

    static byte[] Zip(string name, string content)
    {
        using var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
        using (var w = new StreamWriter(z.CreateEntry("MauY-song/" + name).Open())) w.Write(content);
        return ms.ToArray();
    }

    [Fact]
    public async Task LaDerniereReleaseEstLue()
    {
        var u = new Updater(new Canned(_ => Ok(Release(Url, "sha256:abc"))));
        var info = await u.LatestAsync();
        Assert.Equal(new UpdateInfo("sha256:abc", Url, 1234), info);
    }

    [Fact]
    public async Task UneAdresseHorsDuProjetEstIgnoree()
    {
        var u = new Updater(new Canned(_ => Ok(Release("https://evil.example/MauY.zip", "sha256:abc"))));
        Assert.Null(await u.LatestAsync());
    }

    [Fact]
    public async Task HorsLigneOuErreurNeCasseRien()
    {
        Assert.Null(await new Updater(new Canned(_ => new HttpResponseMessage(HttpStatusCode.Forbidden))).LatestAsync());
        Assert.Null(await new Updater(new Canned(_ => Ok("pas du json"))).LatestAsync());
    }

    [Fact]
    public async Task LeTelechargementVerifieLEmpreinte()
    {
        var zip = Zip("a.txt", "neuf");
        var good = "sha256:" + Convert.ToHexString(SHA256.HashData(zip));
        var work = Path.Combine(TestAudio.TempDir(), "w");
        var u = new Updater(new Canned(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zip) }));

        var folder = await u.DownloadAsync(new UpdateInfo(good, Url, zip.Length), work);
        Assert.Equal("neuf", File.ReadAllText(Path.Combine(folder, "a.txt")));   // le dossier racine du zip est écarté

        await Assert.ThrowsAsync<InvalidDataException>(() => u.DownloadAsync(new UpdateInfo("sha256:00", Url, 1), work));
    }

    [Fact]
    public async Task UneAdresseEtrangereEstRefuseeAuTelechargement()
    {
        var u = new Updater(new Canned(_ => Ok("x")));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            u.DownloadAsync(new UpdateInfo("sha256:1", "https://evil.example/a.zip", 1), TestAudio.TempDir()));
    }

    [Fact]
    public void LeScriptRemplaceLesFichiersPuisRelance()
    {
        var root = TestAudio.TempDir();
        var source = Path.Combine(root, "work", "src");
        var target = Path.Combine(root, "app");
        Directory.CreateDirectory(source); Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(source, "a.txt"), "neuf");
        File.WriteAllText(Path.Combine(source, "start.cmd"), $"@echo ok> \"{Path.Combine(root, "relance.txt")}\"{Environment.NewLine}@exit");  //

        File.WriteAllText(Path.Combine(target, "a.txt"), "ancien");

        Updater.Apply(source, target, 0x7FFFFFF0, Path.Combine(target, "start.cmd"));   // aucun processus de ce numéro

        var marker = Path.Combine(root, "relance.txt");
        for (int i = 0; i < 100 && !File.Exists(marker); i++) Thread.Sleep(100);
        Assert.True(File.Exists(marker), "l'application n'a pas été relancée");
        Assert.Equal("neuf", File.ReadAllText(Path.Combine(target, "a.txt")));
    }

    [Fact]
    public async Task LePremierLancementRetientLaVersionPubliee_PuisUneNouvelleEstProposee()
    {
        var dir = TestAudio.TempDir();
        using var engine = new FakeEngine();
        using var lib = new Library(Path.Combine(dir, "l.db"));
        var vm = new MauY.App.MainViewModel(engine, lib, Path.Combine(dir, "l.db"), a => a());
        var build = "sha256:one";
        vm.Updater = new Updater(new Canned(_ => Ok(Release(Url, build))));

        Assert.Null(await vm.CheckUpdateAsync());   // point de départ
        Assert.Null(await vm.CheckUpdateAsync());   // rien de nouveau
        build = "sha256:two";
        var update = await vm.CheckUpdateAsync();
        Assert.Equal("sha256:two", update?.Build);
        vm.MarkInstalled(update!);
        Assert.Null(await vm.CheckUpdateAsync());
    }

    [Fact]
    public void LActiviteDiscordMontreLeTitreEtLArtiste()
    {
        var t = new Track("x", "Glass City", "Aurora Lines", "Aurora Lines", "Néons", 2022, 2, 1, TimeSpan.FromSeconds(200), "FLAC", 0, 0, 0, "", 0, 0);
        var now = DateTimeOffset.FromUnixTimeSeconds(1_000_000);
        using var json = JsonDocument.Parse(DiscordPresence.ActivityJson(t, 50, 42, Guid.Empty, now));
        var a = json.RootElement.GetProperty("args").GetProperty("activity");
        Assert.Equal("SET_ACTIVITY", json.RootElement.GetProperty("cmd").GetString());
        Assert.Equal(2, a.GetProperty("type").GetInt32());   // « Écoute »
        Assert.Equal("Glass City", a.GetProperty("details").GetString());
        Assert.Equal("Aurora Lines", a.GetProperty("state").GetString());
        Assert.Equal(999_950, a.GetProperty("timestamps").GetProperty("start").GetInt64());
        Assert.Equal(1_000_150, a.GetProperty("timestamps").GetProperty("end").GetInt64());
        using var cleared = JsonDocument.Parse(DiscordPresence.ActivityJson(null, 0, 42, Guid.Empty, now));
        Assert.Equal(JsonValueKind.Null, cleared.RootElement.GetProperty("args").GetProperty("activity").ValueKind);
    }

    [Fact]
    public void LeProtocoleEnvoieOpcodeTailleEtJson()
    {
        var frame = DiscordPresence.Frame(1, "{\"a\":1}");
        Assert.Equal(1, BitConverter.ToInt32(frame, 0));
        Assert.Equal(7, BitConverter.ToInt32(frame, 4));
        Assert.Equal("{\"a\":1}", Encoding.UTF8.GetString(frame, 8, 7));
    }

    [Fact]
    public void DiscordRecoitLaPoigneeDeMainPuisLeTitre()
    {
        var prefix = "mauy-test-" + Guid.NewGuid().ToString("N")[..8] + "-";
        using var server = new NamedPipeServerStream(prefix + "0", PipeDirection.InOut, 1);
        var received = new List<string>();
        var done = new ManualResetEventSlim();
        var listener = Task.Run(() =>
        {
            server.WaitForConnection();
            string Read()
            {
                var head = new byte[8]; server.ReadExactly(head);
                var body = new byte[BitConverter.ToInt32(head, 4)]; server.ReadExactly(body);
                return Encoding.UTF8.GetString(body);
            }
            void Reply() { var f = DiscordPresence.Frame(1, "{}"); server.Write(f); server.Flush(); }
            received.Add(Read()); Reply();   // poignée de main
            received.Add(Read()); Reply();   // activité
            done.Set();
        });

        using var presence = new DiscordPresence("123456", prefix);
        var t = new Track("x", "Glass City", "Aurora Lines", "", "", 0, 0, 0, TimeSpan.FromSeconds(100), "FLAC", 0, 0, 0, "", 0, 0);
        presence.Set(t, 0);

        Assert.True(done.Wait(TimeSpan.FromSeconds(10)), "Discord n'a rien reçu");
        Assert.Contains("\"client_id\":\"123456\"", received[0]);
        Assert.Contains("Glass City", received[1]);
    }

    [Fact]
    public void SansIdentifiantOuSansDiscordRienNePlante()
    {
        using var none = new DiscordPresence("", "mauy-test-absent-");
        none.Set(null, 0);
        using var closed = new DiscordPresence("1", "mauy-test-absent-");
        closed.Set(null, 0);
        Thread.Sleep(400);
    }
}

public class OnlineCoverTests
{
    sealed class Canned(Func<string, string> answer, List<string> asked) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            asked.Add(request.RequestUri!.ToString());
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(answer(request.RequestUri!.ToString())) });
        }
    }

    static Track T(string title = "Corps (19nascar + novosk)", string artist = "Arlen Grace") =>
        new("x", title, artist, artist, "Album", 2022, 1, 1, TimeSpan.FromSeconds(188), "FLAC", 0, 0, 0, "", 0, 0);

    const string Hit = "{\"data\":[{\"album\":{\"cover_xl\":\"https://cdn.example/c.jpg\"}}]}";

    [Fact]
    public async Task LaPochetteVientDeDeezerEtEstGardeeEnMemoire()
    {
        var asked = new List<string>();
        var cover = new OnlineCover(new Canned(_ => Hit, asked));
        Assert.Equal("https://cdn.example/c.jpg", await cover.FindAsync(T()));
        Assert.Equal("https://cdn.example/c.jpg", await cover.FindAsync(T()));
        Assert.Single(asked);   // la seconde fois, rien n'est redemandé
        Assert.Contains("api.deezer.com", asked[0]);
    }

    [Fact]
    public async Task SiLaRechercheStricteEchoueUneRechercheLibreEstTentee()
    {
        var asked = new List<string>();
        var cover = new OnlineCover(new Canned(u => u.Contains("artist%3A") ? "{\"data\":[]}" : Hit, asked));
        Assert.Equal("https://cdn.example/c.jpg", await cover.FindAsync(T()));
        Assert.Equal(2, asked.Count);
    }

    [Fact]
    public async Task ArtisteInconnuOuAdresseNonSecuriseeDonnentRien()
    {
        var asked = new List<string>();
        Assert.Null(await new OnlineCover(new Canned(_ => Hit, asked)).FindAsync(T(artist: "Artiste inconnu")));
        Assert.Empty(asked);   // rien n'est envoyé pour un titre sans artiste
        var http = "{\"data\":[{\"album\":{\"cover_xl\":\"http://cdn.example/c.jpg\"}}]}";
        Assert.Null(await new OnlineCover(new Canned(_ => http, [])).FindAsync(T()));
    }

    [Fact]
    public void DiscordMontreLaPochetteEnGrandEtLeLogoEnPetit()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_000_000);
        using var with = JsonDocument.Parse(DiscordPresence.ActivityJson(T(), 0, 1, Guid.Empty, now, "https://cdn.example/c.jpg"));
        var a = with.RootElement.GetProperty("args").GetProperty("activity").GetProperty("assets");
        Assert.Equal("https://cdn.example/c.jpg", a.GetProperty("large_image").GetString());
        Assert.Equal("logo", a.GetProperty("small_image").GetString());
        using var without = JsonDocument.Parse(DiscordPresence.ActivityJson(T(), 0, 1, Guid.Empty, now));
        Assert.Equal("logo", without.RootElement.GetProperty("args").GetProperty("activity").GetProperty("assets").GetProperty("large_image").GetString());
    }
}
