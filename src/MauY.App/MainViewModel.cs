using System.ComponentModel;
using System.Runtime.CompilerServices;
using MauY.Audio;
using MauY.Core;

namespace MauY.App;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Raise([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected void Raise(params string[] names)
    {
        foreach (var n in names) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }
}

public sealed class TrackRow(Track track) : Observable
{
    bool isPlaying;
    string queueLabel = "";

    public Track Track { get; } = track;
    public string Artist => L.T(Track.Artist);
    public string Album => L.T(Track.Album);
    public string Stars => new('★', Track.Rating);
    public string Number => Track.Number > 0 ? Track.Number.ToString() : "";
    public string Length => Track.Duration > TimeSpan.Zero ? MainViewModel.Time(Track.Duration.TotalSeconds) : "";
    public string Group => $"{Track.Album}|{Track.AlbumArtist}"
        + (Track.Album == "Album inconnu" ? "|" + Path.GetDirectoryName(Track.Path) : "");
    public string Subtitle => Track.Year > 0 ? $"{L.T(Track.AlbumArtist)} · {Track.Year}" : L.T(Track.AlbumArtist);
    public bool IsPlaying { get => isPlaying; set { if (isPlaying != value) { isPlaying = value; Raise(); } } }
    public string QueueLabel { get => queueLabel; set { if (queueLabel != value) { queueLabel = value; Raise(); } } }
}

public sealed record Tab(long? Id, string Name, bool Automatic = false);

public sealed record Imported(string Name, int Found, IReadOnlyList<Wanted> Missing);

public sealed class MainViewModel : Observable
{
    readonly IAudioEngine engine;
    readonly Library library;
    readonly string dbPath;
    readonly Playlists playlists;
    readonly PlayQueue queue = new();
    readonly Action<Action> dispatch;

    Settings settings;
    string query = "";
    string message = "";
    string? loading;      // chemin demandé explicitement, en attente de mpv
    Track? prepared;      // titre confié à mpv pour l'enchaînement
    Track? playing;
    bool isPaused;
    bool finished;        // le moteur n'a plus rien : « lecture » doit recharger
    string? checkedDevice;
    bool virtualDevice;

    public IReadOnlyList<TrackRow> Rows { get; private set; } = [];
    public IReadOnlyList<Track> Visible => Rows.Select(r => r.Track).ToList();
    public IReadOnlyList<Tab> Tabs { get; private set; } = [];
    public long? CurrentPlaylist { get; private set; }

    public event Action? FoldersChanged;

    /// <param name="dispatch">Ramène les événements du moteur sur le thread d'interface.</param>
    public MainViewModel(IAudioEngine engine, Library library, string dbPath, Action<Action>? dispatch = null)
    {
        this.engine = engine;
        this.library = library;
        this.dbPath = dbPath;
        this.dispatch = dispatch ?? (a => a());
        playlists = new Playlists(dbPath);
        Online = new OnlineLyrics(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(dbPath))!, "paroles"));
        settings = Settings.Load(dbPath);

        engine.Volume = settings.Volume;
        engine.ReplayGain = settings.ReplayGain;
        if (settings.Equalizer is { } eq)
            engine.Equalizer = eq.Split(';').Select(g => double.Parse(g, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        if (settings.Crossfeed) engine.Crossfeed = true;
        if (settings.Device != "auto") engine.Device = settings.Device;
        engine.Exclusive = settings.Exclusive;
        queue.Order = settings.Order;

        engine.TrackStarted += path => this.dispatch(() => OnStarted(path));
        engine.QueueEnded += () => this.dispatch(OnEnded);
        engine.Warning += text => this.dispatch(() => Message = text);
        library.Changed += () => this.dispatch(Refresh);

        LoadTabs();
        Refresh();
        Resume();
    }

    // ---------- État affiché ----------

    public string Query { get => query; set { query = value; Raise(); Refresh(); } }
    public string Message { get => message; set { message = value; Raise(); } }
    public Track? Playing { get => playing; private set { playing = value; Raise(); MarkRows(); } }
    public bool IsPaused { get => isPaused; private set { isPaused = value; Raise(); } }
    public bool IsEmpty => library.Folders.Count == 0 && library.Search("").Count == 0;
    public IReadOnlyList<string> Folders => library.Folders;
    public IReadOnlyList<AudioDevice> Devices => engine.Devices;
    public double Position => engine.Position;
    public double Duration => engine.Duration > 0 ? engine.Duration : Playing?.Duration.TotalSeconds ?? 0;

    public string IntactReason =>
        BitPerfect.Check(Playing is null ? null : engine.Output, engine.Volume, engine.ReplayGain).Reason
        // mpv convertit le DSD en PCM : on ne le présente jamais comme intact.
        ?? (Playing?.Codec is "DSF" or "DFF" ? "DSD converti en PCM"
            : engine.Equalizer.Any(g => g != 0) ? "Égaliseur activé"
            : engine.Crossfeed ? "Crossfeed activé"
            : IsVirtualOutput ? "Sortie virtuelle : le son repasse par un autre logiciel" : "");

    /// <summary>Câble ou mélangeur virtuel : ce qui se passe après nous échappe au lecteur.</summary>
    public bool IsVirtualOutput
    {
        get
        {
            var id = engine.Device;
            if (id != checkedDevice)   // la liste des sorties coûte cher : une fois par changement
            {
                checkedDevice = id;
                var name = engine.Devices.FirstOrDefault(d => d.Id == id)?.Name ?? "";
                virtualDevice = id != "auto" && new[] { "VB-Audio", "Voicemeeter", "Virtual" }
                    .Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase));
            }
            return virtualDevice;
        }
    }

    public static string Time(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
    }

    public string Status()
    {
        if (Playing is not { } t) return L.T("Arrêté");
        var output = engine.Output;
        var parts = new List<string> { IsPaused ? L.T("Pause") : L.T("Lecture"), t.Codec };
        if (t.Bitrate > 0) parts.Add($"{t.Bitrate} kbps");
        var rate = output?.SourceRate ?? t.SampleRate;
        if (rate > 0) parts.Add($"{rate} Hz");
        if (output is not null)
            parts.Add(output.SourceChannels switch { 1 => L.T("Mono"), 2 => L.T("Stéréo"), var n => L.F("{0} canaux", n) });
        parts.Add($"{Time(Position)} / {Time(Duration)}");
        return string.Join(" | ", parts);
    }

    // ---------- Paroles et mix ----------

    public OnlineLyrics Online { get; set; }

    public bool OnlineLyricsEnabled
    {
        get => settings.OnlineLyrics;
        set { Save(settings with { OnlineLyrics = value }); Raise(); }
    }

    /// <summary>Le fichier voisin ou le tag ; en ligne seulement si l'utilisateur l'a activé.</summary>
    public async Task<Lyrics?> FindLyricsAsync(Track t, CancellationToken ct = default) =>
        await Task.Run(() => Lyrics.Local(t.Path), ct)
        ?? (OnlineLyricsEnabled ? await Online.FindAsync(t, ct) : null);

    public void MakeMix()
    {
        var mix = Mix.Build(library.Search(""));
        if (mix.Count == 0) { Message = L.T("Ajoute d'abord de la musique."); return; }
        // Seule la liste créée par le mix est remplacée, même si une autre porte le même nom.
        var id = settings.MixPlaylist is { } saved && Tabs.Any(x => x.Id == saved && !x.Automatic)
            ? saved
            : CreatePlaylist(L.T("Mon mix"));
        Save(settings with { MixPlaylist = id });
        playlists.SetTracks(id, mix.Select(t => t.Path).ToList());
        query = "";
        genre = artist = album = null;
        Raise(nameof(Query));
        ShowPlaylist(id);
        if (Rows.Count > 0) Play(Rows[0].Track);
    }

    /// <summary>Une playlist par liste du fichier, avec les titres retrouvés dans la bibliothèque.</summary>
    public IReadOnlyList<Imported> ImportPlaylists(string file)
    {
        var all = library.Search("");
        var done = new List<Imported>();
        long? first = null;
        foreach (var list in PlaylistImport.Read(file))
        {
            var (found, missing) = PlaylistImport.Match(list.Titles, all);
            done.Add(new(list.Name, found.Count, missing));
            if (found.Count == 0) continue;
            var id = CreatePlaylist(L.T(list.Name));
            playlists.SetTracks(id, found.Select(t => t.Path).ToList());
            first ??= id;
        }
        if (first is not null)
        {
            query = "";
            genre = artist = album = null;
            Raise(nameof(Query));
            ShowPlaylist(first);
        }
        return done;
    }

    // ---------- Filtres : genre, puis artiste, puis album ----------

    string? genre, artist, album;

    public string? FilterGenre { get => genre; set { genre = value; Raise(); Refresh(); } }
    public string? FilterArtist { get => artist; set { artist = value; Raise(); Refresh(); } }
    public string? FilterAlbum { get => album; set { album = value; Raise(); Refresh(); } }
    public IReadOnlyList<string> Genres { get; private set; } = [];
    public IReadOnlyList<string> Artists { get; private set; } = [];
    public IReadOnlyList<string> Albums { get; private set; } = [];

    public void ClearFilters()
    {
        genre = artist = album = null;
        Refresh();
    }

    IReadOnlyList<Track> Filter(IReadOnlyList<Track> tracks)
    {
        static List<string> Values(IEnumerable<Track> from, Func<Track, string> field) =>
            from.Select(field).Where(v => v.Length > 0).Distinct().Order(StringComparer.CurrentCultureIgnoreCase).ToList();

        // Un choix devenu impossible (autre genre, autre onglet) est oublié.
        Genres = Values(tracks, t => t.Genre);
        if (genre is not null && !Genres.Contains(genre)) genre = null;
        var byGenre = tracks.Where(t => genre is null || t.Genre == genre).ToList();
        Artists = Values(byGenre, t => t.AlbumArtist);
        if (artist is not null && !Artists.Contains(artist)) artist = null;
        var byArtist = byGenre.Where(t => artist is null || t.AlbumArtist == artist).ToList();
        Albums = Values(byArtist, t => t.Album);
        if (album is not null && !Albums.Contains(album)) album = null;
        Raise(nameof(Genres), nameof(Artists), nameof(Albums));
        return byArtist.Where(t => album is null || t.Album == album).ToList();
    }

    /// <summary>Écrit les tags ; rend un message par fichier qui n'a pas pu l'être.</summary>
    public IReadOnlyList<string> EditTags(IReadOnlyList<Track> tracks, TagChanges changes)
    {
        // Le fichier en cours est ouvert par le moteur : on le libère, puis on reprend au même endroit.
        var current = Playing;
        var reload = current is not null && tracks.Any(t => t.Path == current.Path);
        var position = reload ? engine.Position : 0;
        var paused = IsPaused;
        if (current is not null) engine.Stop();

        var errors = new List<string>();
        foreach (var t in tracks)
        {
            try
            {
                TagWriter.Write(t.Path, changes);
                library.AddFile(t.Path);
            }
            catch (Exception e) { errors.Add($"{Path.GetFileName(t.Path)} : {e.Message}"); }
        }
        Refresh();

        if (current is not null)
        {
            var updated = library.Search("").FirstOrDefault(t => t.Path == current.Path) ?? current;
            queue.Replace(updated);
            LoadCurrent(paused, reload ? position : engine.Position);
        }
        return errors;
    }

    public void Rate(Track t, int rating)
    {
        library.SetRating(t.Path, rating);
        Refresh();
    }

    // ---------- Réglages ----------

    public double Volume
    {
        get => engine.Volume;
        set { engine.Volume = value; settings = settings with { Volume = engine.Volume }; Raise(); }
    }

    public bool Exclusive
    {
        get => engine.Exclusive;
        set { engine.Exclusive = value; Save(settings with { Exclusive = value }); Raise(); }
    }

    public bool ReplayGain
    {
        get => engine.ReplayGain;
        set { engine.ReplayGain = value; Save(settings with { ReplayGain = value }); Raise(); }
    }

    public IReadOnlyList<double> Equalizer => engine.Equalizer;

    public void SetEqualizer(IReadOnlyList<double> gains)
    {
        engine.Equalizer = gains.ToArray();
        Save(settings with { Equalizer = string.Join(";", gains.Select(g => g.ToString(System.Globalization.CultureInfo.InvariantCulture))) });
    }

    public bool Crossfeed
    {
        get => engine.Crossfeed;
        set { engine.Crossfeed = value; Save(settings with { Crossfeed = value }); Raise(); }
    }

    public string Device
    {
        get => engine.Device;
        set { engine.Device = value; Save(settings with { Device = value }); Raise(); }
    }

    public PlayOrder Order
    {
        get => queue.Order;
        set { queue.Order = value; Save(settings with { Order = value }); PrepareNext(); Raise(); }
    }

    public bool StopAfterCurrent
    {
        get => queue.StopAfterCurrent;
        set { queue.StopAfterCurrent = value; PrepareNext(); Raise(); }
    }

    public string? Background
    {
        get => settings.Background;
        set { Save(settings with { Background = value }); Raise(); }
    }

    public double Dim
    {
        get => settings.Dim;
        set { settings = settings with { Dim = value }; Raise(); }
    }

    /// <summary>« fr » ou « en », appliquée au prochain démarrage.</summary>
    public string Language
    {
        get => settings.Language;
        set { Save(settings with { Language = value }); Raise(); }
    }

    /// <summary>Opacité de toute l'application ; jamais assez basse pour la perdre de vue.</summary>
    public double Opacity
    {
        get => Math.Clamp(settings.Opacity, 0.3, 1);
        set { settings = settings with { Opacity = Math.Clamp(value, 0.3, 1) }; Raise(); }
    }

    // ---------- Discord et mises à jour ----------

    public bool DiscordEnabled
    {
        get => settings.Discord;
        set { Save(settings with { Discord = value }); Raise(); }
    }

    public bool DiscordCovers
    {
        get => settings.DiscordCovers;
        set { Save(settings with { DiscordCovers = value }); Raise(); }
    }

    public bool AutoUpdate
    {
        get => settings.AutoUpdate;
        set { Save(settings with { AutoUpdate = value }); Raise(); }
    }

    public Updater Updater { get; set; } = new();

    /// <summary>La mise à jour disponible, ou null. Le premier lancement retient la version publiée comme point de départ.</summary>
    public async Task<UpdateInfo?> CheckUpdateAsync()
    {
        if (await Updater.LatestAsync() is not { } latest) return null;
        if (settings.InstalledBuild is null) { Save(settings with { InstalledBuild = latest.Build }); return null; }
        return latest.Build == settings.InstalledBuild ? null : latest;
    }

    public void MarkInstalled(UpdateInfo update) => Save(settings with { InstalledBuild = update.Build });

    /// <summary>Opacité du mini-lecteur, réglée à part.</summary>
    public double MiniOpacity
    {
        get => Math.Clamp(settings.MiniOpacity, 0.3, 1);
        set { settings = settings with { MiniOpacity = Math.Clamp(value, 0.3, 1) }; Raise(); }
    }

    /// <summary>Opacité du plein écran avec les paroles, réglée à part.</summary>
    public double LyricsOpacity
    {
        get => Math.Clamp(settings.LyricsOpacity, 0.3, 1);
        set { settings = settings with { LyricsOpacity = Math.Clamp(value, 0.3, 1) }; Raise(); }
    }

    void Save(Settings s)
    {
        settings = s;
        s.Save(dbPath);
    }

    public void SaveState() => Save(settings with
    {
        Volume = engine.Volume,
        Exclusive = engine.Exclusive,   // le moteur a pu repasser en partagé de lui-même
        Device = engine.Device,
        LastPath = Playing?.Path,
        LastPosition = Playing is null || finished ? 0 : engine.Position,
    });

    // ---------- Lecture ----------

    public void Play(Track t)
    {
        var list = Visible;
        var index = list.ToList().IndexOf(t);
        if (index < 0) { list = [t]; index = 0; }
        queue.Start(list, index);
        LoadCurrent();
    }

    /// <summary>Recherche dans toute la bibliothèque, sans toucher à la liste affichée.</summary>
    public IReadOnlyList<Track> Find(string text, int max) => library.Search(text).Take(max).ToList();

    /// <summary>Joue ce titre, la file étant la liste donnée (par exemple les résultats d'une recherche).</summary>
    public void PlayList(IReadOnlyList<Track> list, Track t)
    {
        var index = list.ToList().IndexOf(t);
        if (index < 0) { list = [t]; index = 0; }
        queue.Start(list, index);
        LoadCurrent();
    }

    public void TogglePause()
    {
        if (Playing is null)
        {
            if (Rows.Count > 0) Play(Rows[0].Track);
        }
        else if (finished) LoadCurrent();
        else
        {
            IsPaused = !IsPaused;
            engine.Pause(IsPaused);
        }
    }

    public void Next()
    {
        if (queue.Next(userRequested: true) is not null) LoadCurrent();
        Raise(nameof(StopAfterCurrent));
    }

    public void Previous()
    {
        if (Playing is null) return;
        if (engine.Position > 3 && !finished) engine.Seek(0);
        else if (queue.Previous() is not null) LoadCurrent();
    }

    public event Action? Seeked;

    public void Seek(double seconds)
    {
        if (Playing is null || finished) return;
        engine.Seek(seconds);
        Seeked?.Invoke();
    }

    public void Stop()
    {
        engine.Stop();
        loading = null;
        prepared = null;
        finished = false;
        Playing = null;
        IsPaused = false;
    }

    public void PlayNext(Track t) { queue.PlayNext(t); PrepareNext(); MarkRows(); }
    public void Enqueue(Track t) { queue.Enqueue(t); PrepareNext(); MarkRows(); }

    void LoadCurrent(bool paused = false, double start = 0)
    {
        var track = queue.Current;
        // Fichier disparu : on avance, sans boucler indéfiniment.
        for (int tries = 0; track is not null && !File.Exists(track.Path); tries++)
        {
            Message = L.F("Fichier introuvable : {0}", Path.GetFileName(track.Path));
            track = tries <= Rows.Count ? queue.Next(userRequested: true) : null;
        }
        if (track is null) { Stop(); return; }

        finished = false;
        prepared = null;
        loading = track.Path;
        IsPaused = paused;
        Playing = track;
        engine.Load(track.Path, paused, start);
        PrepareNext();
    }

    void PrepareNext()
    {
        if (Playing is null || finished) return;
        var next = queue.PeekNext();
        prepared = next is not null && File.Exists(next.Path) ? next : null;
        engine.SetNext(prepared?.Path);
    }

    void OnStarted(string path)
    {
        if (path == loading) { loading = null; return; }
        if (prepared?.Path != path) return;
        loading = null;   // le titre demandé était illisible : mpv est passé au suivant
        // mpv a enchaîné tout seul : on avance la file d'autant.
        CountPlay();
        queue.Next();
        Playing = queue.Current;
        PrepareNext();
    }

    // Titre allé jusqu'au bout. La liste n'est pas reconstruite : elle sauterait pendant la lecture.
    void CountPlay()
    {
        if (Playing is not null) library.AddPlay(Playing.Path);
    }

    void OnEnded()
    {
        if (Playing is null) return;
        if (loading is null && !finished) CountPlay();
        loading = null;
        if (queue.Next() is { } next && next != Playing) { LoadCurrent(); return; }
        finished = true;
        IsPaused = true;
        queue.StopAfterCurrent = false;
        Raise(nameof(StopAfterCurrent));
    }

    void Resume()
    {
        if (settings.LastPath is null || !File.Exists(settings.LastPath)) return;
        var all = library.Search("");
        var index = all.ToList().FindIndex(t => t.Path == settings.LastPath);
        if (index < 0) return;
        queue.Start(all, index);
        LoadCurrent(paused: true, start: settings.LastPosition);
    }

    // ---------- Liste, dossiers, playlists ----------

    public bool IsAutomatic => CurrentPlaylist is { } id && playlists.Query(id) is not null;

    public void Refresh()
    {
        IReadOnlyList<Track> tracks;
        if (CurrentPlaylist is not { } id) tracks = library.Search(query);
        else if (playlists.Query(id) is { } saved) tracks = library.Search(saved).Where(TrackQuery.Compile(query)).ToList();
        else
        {
            var all = library.Search("").ToDictionary(t => t.Path, StringComparer.OrdinalIgnoreCase);
            tracks = playlists.Tracks(id)
                .Select(p => all.GetValueOrDefault(p) ?? TagReader.Read(p))
                .OfType<Track>()
                .Where(TrackQuery.Compile(query))
                .ToList();
        }

        Rows = Filter(tracks).Select(t => new TrackRow(t)).ToList();
        MarkRows();
        Raise(nameof(Rows), nameof(IsEmpty));
    }

    void MarkRows()
    {
        foreach (var row in Rows)
        {
            row.IsPlaying = row.Track.Path == Playing?.Path;
            row.QueueLabel = queue.QueuePosition(row.Track)?.ToString() ?? "";
        }
    }

    public async Task AddPathsAsync(IEnumerable<string> paths)
    {
        var list = paths.ToList();
        await Task.Run(() =>
        {
            foreach (var p in list)
            {
                if (Directory.Exists(p)) library.AddFolder(p);
                else if (File.Exists(p)) library.AddFile(p);
            }
        });
        await library.ScanAsync();
        Refresh();
        FoldersChanged?.Invoke();
    }

    public void RemoveFolder(string folder)
    {
        library.RemoveFolder(folder);
        Raise(nameof(Folders));
        FoldersChanged?.Invoke();
    }

    void LoadTabs()
    {
        Tabs = [new Tab(null, L.T("Bibliothèque")),
            .. playlists.All().Select(p => new Tab(p.Id, p.Name, playlists.Query(p.Id) is not null))];
        Raise(nameof(Tabs));
    }

    public long CreatePlaylist(string name, string? search = null)
    {
        var id = playlists.Create(name, search);
        LoadTabs();
        return id;
    }

    public void RenamePlaylist(long id, string name) { playlists.Rename(id, name); LoadTabs(); }

    public void DeletePlaylist(long id)
    {
        playlists.Delete(id);
        if (CurrentPlaylist == id) ShowPlaylist(null);
        LoadTabs();
    }

    public void ShowPlaylist(long? id)
    {
        CurrentPlaylist = id;
        Raise(nameof(CurrentPlaylist));
        Refresh();
    }

    public void AddToPlaylist(long id, Track t)
    {
        if (playlists.Query(id) is not null) return;
        playlists.SetTracks(id, [.. playlists.Tracks(id), t.Path]);
        if (CurrentPlaylist == id) Refresh();
    }

    public void MoveInPlaylist(int from, int to) => EditPlaylist(paths =>
    {
        var item = paths[from];
        paths.RemoveAt(from);
        paths.Insert(Math.Clamp(to, 0, paths.Count), item);
    });

    public void RemoveFromPlaylist(int index) => EditPlaylist(paths => paths.RemoveAt(index));

    // Les positions sont celles de la liste affichée : pas de modification pendant une recherche.
    void EditPlaylist(Action<List<string>> edit)
    {
        if (CurrentPlaylist is not { } id || IsAutomatic || query.Length > 0 || genre is not null || artist is not null || album is not null) return;
        var paths = Rows.Select(r => r.Track.Path).ToList();
        edit(paths);
        playlists.SetTracks(id, paths);
        Refresh();
    }
}
