using MauY.App;
using MauY.Core;

namespace MauY.Tests;

public sealed class MainViewModelTests : IDisposable
{
    readonly string dir = TestAudio.TempDir();
    readonly string music;
    readonly string db;
    readonly FakeEngine engine = new();
    readonly Library library;
    readonly string a, b, c;

    public MainViewModelTests()
    {
        music = Path.Combine(dir, "musique");
        db = Path.Combine(dir, "library.db");
        a = Make("a.wav", "Alpha", 1);
        b = Make("b.wav", "Bravo", 2);
        c = Make("c.wav", "Charlie", 3);
        library = new Library(db);
        library.AddFolder(music);
        library.ScanAsync().Wait();
    }

    string Make(string file, string title, uint number)
    {
        var p = TestAudio.Wav(music, file);
        TestAudio.Tag(p, title, "Artiste", "Album", 2023, number);
        return p;
    }

    MainViewModel New() => new(engine, library, db);
    static Track Find(MainViewModel vm, string title) => vm.Visible.Single(t => t.Title == title);

    [Fact]
    public void DoubleClicLitEtPrepareLeSuivant()
    {
        var vm = New();
        vm.Play(Find(vm, "Alpha"));
        Assert.Equal(a, engine.Loaded);
        Assert.Equal(b, engine.NextPath);
        Assert.Equal("Alpha", vm.Playing!.Title);
        Assert.True(vm.Rows[0].IsPlaying);
    }

    [Fact]
    public void LaLectureEnchaineToutSeule()
    {
        var vm = New();
        vm.Play(Find(vm, "Alpha"));
        engine.Finish();
        Assert.Equal("Bravo", vm.Playing!.Title);
        Assert.Equal(c, engine.NextPath);
        engine.Finish();
        engine.Finish();
        Assert.True(vm.IsPaused);
    }

    [Fact]
    public void RepeterLeTitreRestePareil()
    {
        var vm = New();
        vm.Order = PlayOrder.RepeatOne;
        vm.Play(Find(vm, "Alpha"));
        engine.Finish();
        Assert.Equal("Alpha", vm.Playing!.Title);
        Assert.Equal(a, engine.NextPath);
    }

    [Fact]
    public void ArreterApresLeTitre()
    {
        var vm = New();
        vm.Play(Find(vm, "Alpha"));
        vm.StopAfterCurrent = true;
        Assert.Null(engine.NextPath);
        engine.Finish();
        Assert.True(vm.IsPaused);
        Assert.False(vm.StopAfterCurrent);
        vm.TogglePause();
        Assert.Equal(a, engine.Loaded);
        Assert.False(engine.Paused);
    }

    [Fact]
    public void RechercheFiltreSansCouperLaLecture()
    {
        var vm = New();
        vm.Play(Find(vm, "Alpha"));
        vm.Query = "charlie";
        Assert.Equal("Charlie", Assert.Single(vm.Visible).Title);
        Assert.Equal("Alpha", vm.Playing!.Title);
        Assert.Equal(b, engine.NextPath);
    }

    [Fact]
    public void PrecedentApres3sRedemarreLeTitre()
    {
        var vm = New();
        vm.Play(Find(vm, "Bravo"));
        engine.Position = 10;
        vm.Previous();
        Assert.Equal((b, 0d), (engine.Loaded, engine.Position));
        vm.Previous();
        Assert.Equal(a, engine.Loaded);
    }

    [Fact]
    public void RepriseEnPauseAuMemeEndroit()
    {
        var vm = New();
        vm.Play(Find(vm, "Bravo"));
        vm.Volume = 55;
        engine.Position = 0.5;
        vm.SaveState();

        var again = New();
        Assert.Equal("Bravo", again.Playing!.Title);
        Assert.True(again.IsPaused);
        Assert.True(engine.Paused);
        Assert.Equal(0.5, engine.StartedAt);
        Assert.Equal(55, engine.Volume);
    }

    [Fact]
    public void FichierDisparuPasseAuSuivant()
    {
        var vm = New();
        File.Delete(a);
        vm.Play(Find(vm, "Alpha"));
        Assert.Equal(b, engine.Loaded);
        Assert.Contains("a.wav", vm.Message);
    }

    [Fact]
    public void FichierIllisibleLeSuivantPrendLeRelais()
    {
        var vm = New();
        engine.Unreadable = a;
        vm.Play(Find(vm, "Alpha"));
        engine.Finish();
        Assert.Equal("Bravo", vm.Playing!.Title);
        Assert.Equal(c, engine.NextPath);
    }

    [Fact]
    public void FileDAttenteNumerotee()
    {
        var vm = New();
        vm.Play(Find(vm, "Alpha"));
        vm.Enqueue(Find(vm, "Charlie"));
        Assert.Equal("1", vm.Rows[2].QueueLabel);
        Assert.Equal(c, engine.NextPath);
        engine.Finish();
        Assert.Equal("", vm.Rows[2].QueueLabel);
    }

    [Fact]
    public void BarreDEtat()
    {
        var vm = New();
        Assert.Equal("Arrêté", vm.Status());
        vm.Play(Find(vm, "Alpha"));
        engine.Position = 62;
        engine.Duration = 145;
        engine.Output = new(false, 44100, 48000, "s16", "float", 2, 2);
        var t = vm.Playing!;
        Assert.Equal($"Lecture | WAV | {t.Bitrate} kbps | 44100 Hz | Stéréo | 1:02 / 2:25", vm.Status());
        Assert.Equal("Mode partagé", vm.IntactReason);
    }

    [Fact]
    public async Task LeDsdNEstJamaisAnnonceIntact()
    {
        var dsd = Path.Combine(music, "z.dff");
        File.WriteAllBytes(dsd, new byte[64]);
        await library.ScanAsync();
        var vm = New();
        vm.Play(vm.Visible.Single(t => t.Codec == "DFF"));
        engine.Output = new(true, 352800, 352800, "float", "s32", 2, 2);
        Assert.Equal("DSD converti en PCM", vm.IntactReason);
    }

    [Fact]
    public void UneSortieVirtuelleNEstPasAnnonceeIntacte()
    {
        var vm = New();
        vm.Play(Find(vm, "Alpha"));
        engine.Output = new(true, 44100, 44100, "s16", "s32", 2, 2);
        vm.Device = "cable";
        Assert.Equal("Sortie virtuelle : le son repasse par un autre logiciel", vm.IntactReason);
        vm.Device = "carte";
        Assert.Equal("", vm.IntactReason);
    }

    [Fact]
    public void RechercheRapideSurDixMilleTitres()
    {
        var file = Path.Combine(dir, "gros.db");
        using var big = new Library(file);
        using (var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={file};Pooling=False"))
        {
            c.Open();
            using var tx = c.BeginTransaction();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM n WHERE i<10000) " +
                "INSERT INTO tracks(path,title,artist,albumartist,album,year,disc,number,duration,codec,bitrate,samplerate,modified,search) SELECT 'Z:/x/'||i||'.flac','Titre '||i,'Artiste '||(i/120),'Artiste '||(i/120),'Album '||(i/12),2000,1,i%12,0,'FLAC',900,44100,1,'titre '||i||' artiste' FROM n";
            cmd.ExecuteNonQuery();
            tx.Commit();
        }
        var vm = new MainViewModel(engine, big, file);
        Assert.Equal(10000, vm.Rows.Count);
        vm.Query = "titre";   // première frappe
        var watch = System.Diagnostics.Stopwatch.StartNew();
        foreach (var q in new[] { "titre 1", "titre 12", "titre 123", "titre 12", "titre 1", "" }) vm.Query = q;
        var each = watch.Elapsed.TotalMilliseconds / 6;
        Assert.True(each < 100, $"{each:0} ms par frappe");
    }

    [Fact]
    public void MonMixCreeSaListeEtNeRemplaceQueLaSienne()
    {
        var vm = New();
        var mine = vm.CreatePlaylist("Mon mix");   // une liste de l'utilisateur, au même nom
        vm.AddToPlaylist(mine, Find(vm, "Alpha"));
        vm.Query = "bravo";

        vm.MakeMix();
        var id = vm.CurrentPlaylist!.Value;
        Assert.NotEqual(mine, id);
        Assert.Equal("", vm.Query);
        Assert.Equal(3, vm.Rows.Count);
        Assert.Equal(vm.Rows[0].Track.Path, engine.Loaded);

        New().MakeMix();
        vm = New();
        Assert.Equal(3, vm.Tabs.Count);   // Bibliothèque + la sienne + une seule liste de mix
        vm.ShowPlaylist(mine);
        Assert.Single(vm.Rows);
    }

    [Fact]
    public async Task LesParolesEnLigneNeSontDemandeesQueSiOnLesActive()
    {
        TestAudio.Tag(a, "Alpha", "Artiste", "Album", 2023, 1);
        var web = new CountingWeb();
        var vm = New();
        vm.Online = new OnlineLyrics(Path.Combine(dir, "paroles"), web);
        var track = Find(vm, "Alpha");

        Assert.False(vm.OnlineLyricsEnabled);
        Assert.Null(await vm.FindLyricsAsync(track));
        Assert.Equal(0, web.Calls);

        vm.OnlineLyricsEnabled = true;
        Assert.True(New().OnlineLyricsEnabled);
        Assert.Equal("en ligne", (await vm.FindLyricsAsync(track))!.Lines[0].Text);
        File.WriteAllText(Path.ChangeExtension(a, ".lrc"), "[00:00.00]local");
        Assert.Equal("local", (await vm.FindLyricsAsync(track))!.Lines[0].Text);
        Assert.Equal(1, web.Calls);
    }

    sealed class CountingWeb : System.Net.Http.HttpMessageHandler
    {
        public int Calls;
        protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage r, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.OK)
                { Content = new System.Net.Http.StringContent("""{"plainLyrics":"en ligne"}""") });
        }
    }

    [Fact]
    public void ImporterUneListeCreeLaPlaylistEtListeLesManquants()
    {
        var file = Path.Combine(dir, "Route.txt");
        File.WriteAllText(file, "Artiste - Charlie\nArtiste - Alpha\nPersonne - Rien\n");
        var vm = New();
        var done = Assert.Single(vm.ImportPlaylists(file));
        Assert.Equal(("Route", 2), (done.Name, done.Found));
        Assert.Equal("Rien", Assert.Single(done.Missing).Title);
        Assert.Equal(["Charlie", "Alpha"], vm.Visible.Select(t => t.Title));   // l'ordre de la liste importée

        File.WriteAllText(file, "Personne - Rien\n");
        var tabs = vm.Tabs.Count;
        Assert.Equal(0, Assert.Single(vm.ImportPlaylists(file)).Found);
        Assert.Equal(tabs, vm.Tabs.Count);   // pas de playlist vide
    }

    [Fact]
    public void VideSiAucunDossier()
    {
        using var empty = new Library(Path.Combine(dir, "vide.db"));
        Assert.True(new MainViewModel(engine, empty, Path.Combine(dir, "vide.db")).IsEmpty);
        Assert.False(New().IsEmpty);
    }

    [Fact]
    public async Task DeposerDossierEtFichier()
    {
        var other = Path.Combine(dir, "autre");
        TestAudio.Wav(other, "d.wav");
        var alone = TestAudio.Wav(Path.Combine(dir, "seul"), "e.wav");
        File.WriteAllText(Path.Combine(dir, "image.jpg"), "x");
        var vm = New();
        await vm.AddPathsAsync([other, alone, Path.Combine(dir, "image.jpg")]);
        Assert.Equal(5, vm.Visible.Count);
    }

    [Fact]
    public void PlaylistRemplaceLaListeAffichee()
    {
        var vm = New();
        var id = vm.CreatePlaylist("Soir");
        vm.AddToPlaylist(id, Find(vm, "Charlie"));
        vm.AddToPlaylist(id, Find(vm, "Alpha"));
        vm.ShowPlaylist(id);
        Assert.Equal(["Charlie", "Alpha"], vm.Visible.Select(t => t.Title));
        vm.ShowPlaylist(null);
        Assert.Equal(3, vm.Visible.Count);
    }

    [Fact]
    public void ReordonnerEtRetirerDansUnePlaylist()
    {
        var vm = New();
        var id = vm.CreatePlaylist("Soir");
        foreach (var t in vm.Visible.ToList()) vm.AddToPlaylist(id, t);
        vm.ShowPlaylist(id);
        vm.MoveInPlaylist(2, 0);
        vm.RemoveFromPlaylist(1);
        var again = New();
        again.ShowPlaylist(id);
        Assert.Equal(["Charlie", "Bravo"], again.Visible.Select(t => t.Title));
    }

    public void Dispose() => library.Dispose();
}
