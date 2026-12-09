using Microsoft.Data.Sqlite;

namespace MauY.Core;

public sealed class Playlists : IDisposable
{
    readonly SqliteConnection db;

    public Playlists(string dbPath)
    {
        db = Database.Open(dbPath);
        db.Run("""
            CREATE TABLE IF NOT EXISTS playlists(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT);
            CREATE TABLE IF NOT EXISTS playlist_tracks(playlist INT, pos INT, path TEXT);
            """);
        if (db.Query("SELECT 1 FROM pragma_table_info('playlists') WHERE name='query'", _ => 1).Count == 0)
            db.Run("ALTER TABLE playlists ADD COLUMN query TEXT");
    }

    /// <param name="query">Une recherche en fait une liste automatique.</param>
    public long Create(string name, string? query = null)
    {
        using var cmd = db.Command("INSERT INTO playlists(name,query) VALUES(@p0,@p1) RETURNING id", name, query);
        return (long)cmd.ExecuteScalar()!;
    }

    public string? Query(long id) =>
        db.Query("SELECT query FROM playlists WHERE id=@p0", r => r.IsDBNull(0) ? null : r.GetString(0), id).FirstOrDefault();

    public void Rename(long id, string name) => db.Run("UPDATE playlists SET name=@p0 WHERE id=@p1", name, id);

    public void Delete(long id) =>
        db.Run("DELETE FROM playlists WHERE id=@p0; DELETE FROM playlist_tracks WHERE playlist=@p0", id);

    public void SetTracks(long id, IReadOnlyList<string> paths)
    {
        using var tx = db.BeginTransaction();
        using (var delete = db.Command("DELETE FROM playlist_tracks WHERE playlist=@p0", id))
        {
            delete.Transaction = tx;
            delete.ExecuteNonQuery();
        }
        for (int i = 0; i < paths.Count; i++)
        {
            using var insert = db.Command("INSERT INTO playlist_tracks VALUES(@p0,@p1,@p2)", id, i, paths[i]);
            insert.Transaction = tx;
            insert.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public IReadOnlyList<(long Id, string Name)> All() =>
        db.Query("SELECT id, name FROM playlists ORDER BY id", r => (r.GetInt64(0), r.GetString(1)));

    public IReadOnlyList<string> Tracks(long id) =>
        db.Query("SELECT path FROM playlist_tracks WHERE playlist=@p0 ORDER BY pos", r => r.GetString(0), id);

    public void Dispose() => db.Dispose();
}
