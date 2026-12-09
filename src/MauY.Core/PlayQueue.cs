namespace MauY.Core;

public enum PlayOrder { Normal, RepeatAll, RepeatOne, ShuffleTracks, ShuffleAlbums }

/// <summary>Ordre des titres : « Lire ensuite », puis la file, puis la liste affichée.</summary>
public class PlayQueue
{
    IReadOnlyList<Track> context = [];
    List<int> sequence = [];
    int position = -1;
    readonly List<Track> playNext = [];
    readonly List<Track> queued = [];
    PlayOrder order;

    public Track? Current { get; private set; }
    public bool StopAfterCurrent { get; set; }

    public PlayOrder Order
    {
        get => order;
        set
        {
            if (order == value) return;
            var index = position >= 0 ? sequence[position] : -1;
            order = value;
            if (index >= 0) Build(index);
        }
    }

    public void Start(IReadOnlyList<Track> list, int index)
    {
        context = list.ToList();
        Build(index);
        Current = context[index];
    }

    /// <summary>Un titre a été modifié (tags) : on garde sa place partout.</summary>
    public void Replace(Track updated)
    {
        context = context.Select(t => t.Path == updated.Path ? updated : t).ToList();
        for (int i = 0; i < playNext.Count; i++) if (playNext[i].Path == updated.Path) playNext[i] = updated;
        for (int i = 0; i < queued.Count; i++) if (queued[i].Path == updated.Path) queued[i] = updated;
        if (Current?.Path == updated.Path) Current = updated;
    }

    public void PlayNext(Track t) => playNext.Insert(0, t);
    public void Enqueue(Track t) => queued.Add(t);

    public int? QueuePosition(Track t)
    {
        var i = playNext.Concat(queued).ToList().FindIndex(x => x.Path == t.Path);
        return i < 0 ? null : i + 1;
    }

    public Track? PeekNext()
    {
        if (StopAfterCurrent) return null;
        if (order == PlayOrder.RepeatOne) return Current;
        return playNext.FirstOrDefault() ?? queued.FirstOrDefault() ?? At(Following());
    }

    /// <param name="userRequested">Bouton « suivant » : ignore « répéter le titre » et « arrêter après ».</param>
    public Track? Next(bool userRequested = false)
    {
        if (userRequested) StopAfterCurrent = false;
        else if (StopAfterCurrent) return null;
        else if (order == PlayOrder.RepeatOne) return Current;

        var pending = playNext.Count > 0 ? playNext : queued;
        if (pending.Count > 0)
        {
            Current = pending[0];
            pending.RemoveAt(0);
            return Current;
        }

        var next = Following();
        if (next < 0) return null;
        position = next;
        return Current = At(position);
    }

    public Track? Previous()
    {
        if (position < 0) return Current;
        // Après un titre de la file, « précédent » revient au titre de la liste.
        if (Current == context[sequence[position]])
        {
            if (position > 0) position--;
            else if (order == PlayOrder.RepeatAll) position = sequence.Count - 1;
        }
        return Current = At(position);
    }

    int Following()
    {
        if (position + 1 < sequence.Count) return position + 1;
        return order == PlayOrder.RepeatAll && sequence.Count > 0 ? 0 : -1;
    }

    Track? At(int i) => i < 0 ? null : context[sequence[i]];

    void Build(int index)
    {
        var all = Enumerable.Range(0, context.Count);
        switch (order)
        {
            case PlayOrder.ShuffleTracks:
                var others = all.Where(i => i != index).ToArray();
                Random.Shared.Shuffle(others);
                sequence = [index, .. others];
                position = 0;
                break;
            case PlayOrder.ShuffleAlbums:
                var albums = all.GroupBy(i => (context[i].AlbumArtist, context[i].Album))
                                .Select(g => g.ToList()).ToList();
                var first = albums.First(g => g.Contains(index));
                var rest = albums.Where(g => g != first).ToArray();
                Random.Shared.Shuffle(rest);
                var at = first.IndexOf(index);
                sequence = [.. first.Skip(at), .. rest.SelectMany(g => g), .. first.Take(at)];
                position = 0;
                break;
            default:
                sequence = all.ToList();
                position = index;
                break;
        }
    }
}
