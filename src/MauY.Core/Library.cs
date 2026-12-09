using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;

namespace MauY.Core;

public sealed class Library : IDisposable
{
    readonly SqliteConnection db;
    readonly object gate = new();
    readonly SemaphoreSlim scanning = new(1);

    public event Action? Changed;

    public Library(string dbPath)
    {
        db = Database.Open(dbPath);
        db.Run("""
            CREATE TABLE IF NOT EXISTS folders(path TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS tracks(
                path TEXT PRIMARY KEY, title TEXT, artist TEXT, albumartist TEXT, album TEXT,
                year INT, disc INT, number INT, duration INT, codec TEXT, bitrate INT, samplerate INT,
                modified INT, search TEXT);
            -- Notes et écoutes à part : un rescan ne les efface jamais.
            CREATE TABLE IF NOT EXISTS stats(path TEXT PRIMARY KEY, rating INT DEFAULT 0, plays INT DEFAULT 0);
            """);
        if (db.Query("SELECT 1 FROM pragma_table_info('tracks') WHERE name='genre'", _ => 1).Count == 0)
            // modified=0 : chaque fichier sera relu une fois pour trouver son genre.
            db.Run("ALTER TABLE tracks ADD COLUMN genre TEXT DEFAULT ''; UPDATE tracks SET modified=0");
    }

    List<Track>? cache;   // tous les titres, triés ; refait après une modification

    public void SetRating(string path, int rating) => Stat(path,
        "INSERT INTO stats(path,rating) VALUES(@p0,@p1) ON CONFLICT(path) DO UPDATE SET rating=@p1", Math.Clamp(rating, 0, 5));

    public void AddPlay(string path) => Stat(path,
        "INSERT INTO stats(path,plays) VALUES(@p0,@p1) ON CONFLICT(path) DO UPDATE SET plays=plays+@p1", 1);

    void Stat(string path, string sql, int value)
    {
        lock (gate)
        {
            db.Run(sql, path, value);
            cache = null;
        }
    }

    public IReadOnlyList<string> Folders
    {
        get { lock (gate) return db.Query("SELECT path FROM folders ORDER BY path", r => r.GetString(0)); }
    }

    public void AddFolder(string folder)
    {
        lock (gate) db.Run("INSERT OR IGNORE INTO folders VALUES(@p0)", Path.GetFullPath(folder));
    }

    public void RemoveFolder(string folder)
    {
        var prefix = Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar;
        lock (gate)
        {
            db.Run("DELETE FROM folders WHERE path=@p0", folder);
            db.Run("DELETE FROM tracks WHERE substr(path,1,length(@p0))=@p0", prefix);
            cache = null;
        }
        Changed?.Invoke();
    }

    public void AddFile(string path)
    {
        if (!TagReader.IsAudio(path) || TagReader.Read(Path.GetFullPath(path)) is not { } t) return;
        lock (gate) Insert(t);
        Changed?.Invoke();
    }

    public async Task ScanAsync(IProgress<int>? progress = null, CancellationToken ct = default)
    {
        await scanning.WaitAsync(ct);
        try
        {
            if (await Task.Run(() => Scan(progress, ct), ct)) Changed?.Invoke();
        }
        finally { scanning.Release(); }
    }

    bool Scan(IProgress<int>? progress, CancellationToken ct)
    {
        Dictionary<string, long> known;
        lock (gate)
            known = db.Query("SELECT path, modified FROM tracks", r => (r.GetString(0), r.GetInt64(1)))
                      .ToDictionary(x => x.Item1, x => x.Item2, StringComparer.OrdinalIgnoreCase);

        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var batch = new List<Track>();
        bool changed = false;
        int count = 0;

        void Flush()
        {
            if (batch.Count == 0) return;
            lock (gate)
            {
                using var tx = db.BeginTransaction();
                foreach (var t in batch) Insert(t, tx);
                tx.Commit();
            }
            batch.Clear();
            changed = true;
        }

        foreach (var folder in Folders.Where(Directory.Exists))
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*", options).Where(TagReader.IsAudio))
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report(++count);
                if (known.TryGetValue(file, out var ticks) && ticks == File.GetLastWriteTimeUtc(file).Ticks) continue;
                if (TagReader.Read(file) is { } t) batch.Add(t);
                if (batch.Count >= 200) Flush();
            }
        }
        Flush();

        // Un dossier (ou un disque) absent ne vide pas la bibliothèque : on ne retire
        // un titre que si son fichier manque alors que son dossier racine est là.
        var roots = Folders.Select(f => Path.TrimEndingDirectorySeparator(f) + Path.DirectorySeparatorChar).ToList();
        foreach (var path in known.Keys)
        {
            if (File.Exists(path)) continue;
            var root = roots.FirstOrDefault(r => path.StartsWith(r, StringComparison.OrdinalIgnoreCase));
            if (!Directory.Exists(root ?? Path.GetDirectoryName(path))) continue;
            lock (gate)
            {
                db.Run("DELETE FROM tracks WHERE path=@p0", path);
                cache = null;
            }
            changed = true;
        }
        return changed;
    }

    void Insert(Track t, SqliteTransaction? tx = null)
    {
        using var cmd = db.Command(
            "INSERT OR REPLACE INTO tracks(path,title,artist,albumartist,album,year,disc,number,duration,codec," +
            "bitrate,samplerate,modified,search,genre) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,'',@p13)",
            t.Path, t.Title, t.Artist, t.AlbumArtist, t.Album, t.Year, t.Disc, t.Number, t.Duration.Ticks,
            t.Codec, t.Bitrate, t.SampleRate, t.ModifiedTicks, t.Genre);
        cmd.Transaction = tx;
        cmd.ExecuteNonQuery();
        cache = null;
    }

    static Track Map(SqliteDataReader r) => new(
        r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4),
        r.GetInt32(5), r.GetInt32(6), r.GetInt32(7), TimeSpan.FromTicks(r.GetInt64(8)),
        r.GetString(9), r.GetInt32(10), r.GetInt32(11), r.GetInt64(12),
        r.GetString(13), r.GetInt32(14), r.GetInt32(15));

    /// <summary>Voir <see cref="TrackQuery"/> : sans casse ni accents.</summary>
    public IReadOnlyList<Track> Search(string query)
    {
        List<Track> all;
        lock (gate)
        {
            if (cache is null)
            {
                var cmp = StringComparer.CurrentCultureIgnoreCase;
                cache = db.Query(
                        "SELECT t.path,title,artist,albumartist,album,year,disc,number,duration,codec,bitrate,samplerate," +
                        "modified,IFNULL(genre,''),IFNULL(rating,0),IFNULL(plays,0) FROM tracks t LEFT JOIN stats s ON s.path=t.path", Map)
                    .OrderBy(t => t.AlbumArtist, cmp).ThenBy(t => t.Year).ThenBy(t => t.Album, cmp)
                    .ThenBy(t => t.Disc).ThenBy(t => t.Number).ThenBy(t => t.Path, cmp).ToList();
            }
            all = cache;
        }
        return string.IsNullOrWhiteSpace(query) ? all.ToList() : all.Where(TrackQuery.Compile(query)).ToList();
    }

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Normalized = new();

    public static string Normalize(string text)
    {
        if (Normalized.TryGetValue(text, out var done)) return done;
        var result = string.Concat(text.Normalize(NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
            .ToLowerInvariant();
        if (Normalized.Count > 50_000) Normalized.Clear();
        return Normalized[text] = result;
    }

    public void Dispose() => db.Dispose();
}
