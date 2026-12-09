namespace MauY.Core;

/// <summary>Rescanne la bibliothèque 2 s après le dernier changement dans un dossier suivi.</summary>
public sealed class FolderWatcher : IDisposable
{
    readonly Library library;
    readonly Timer timer;
    readonly List<FileSystemWatcher> watchers = [];

    public FolderWatcher(Library library)
    {
        this.library = library;
        timer = new Timer(_ => Rescan());
        Refresh();
    }

    public void Refresh()
    {
        Clear();
        foreach (var folder in library.Folders.Where(Directory.Exists))
        {
            var w = new FileSystemWatcher(folder) { IncludeSubdirectories = true };
            w.Created += Touched;
            w.Deleted += Touched;
            w.Renamed += (s, e) => Touched(s, e);
            w.Changed += Touched;
            w.EnableRaisingEvents = true;
            watchers.Add(w);
        }
    }

    void Touched(object sender, FileSystemEventArgs e) => timer.Change(2000, Timeout.Infinite);

    async void Rescan()
    {
        try { await library.ScanAsync(); }
        catch (Exception) { /* base fermée ou dossier disparu : le prochain scan rattrapera */ }
    }

    void Clear()
    {
        foreach (var w in watchers) w.Dispose();
        watchers.Clear();
    }

    public void Dispose()
    {
        Clear();
        timer.Dispose();
    }
}
