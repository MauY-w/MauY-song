using MauY.Audio;

namespace MauY.Tests;

/// <summary>Remplace la carte son : retient ce qu'on lui demande et rejoue les événements de mpv.</summary>
sealed class FakeEngine : IAudioEngine
{
    public string? Loaded, NextPath;
    public bool Paused, Stopped;
    public string? Unreadable;
    public double StartedAt;
    public double Position { get; set; }
    public double Duration { get; set; }
    public double Volume { get; set; } = 100;
    public bool Exclusive { get; set; }
    public bool ReplayGain { get; set; }
    public IReadOnlyList<double> Equalizer { get; set; } = new double[10];
    public bool Crossfeed { get; set; }
    public string Device { get; set; } = "auto";
    public IReadOnlyList<AudioDevice> Devices => [new("auto", "Par défaut"), new("cable", "Hi-Fi Cable Input (VB-Audio Hi-Fi Cable)"), new("carte", "Haut-parleurs (Focusrite USB Audio)")];
    public OutputState? Output { get; set; }

    public event Action<string>? TrackStarted;
    public event Action? QueueEnded;
    public event Action<string>? Warning;

    public void Load(string path, bool paused = false, double startSeconds = 0)
    {
        Loaded = path; Paused = paused; StartedAt = startSeconds; Position = startSeconds; NextPath = null; Stopped = false;
        if (path != Unreadable) TrackStarted?.Invoke(path);
    }

    /// <summary>Le titre finit tout seul : mpv enchaîne ou signale la fin.</summary>
    public void Finish()
    {
        if (NextPath is { } next)
        {
            Loaded = next; NextPath = null; Position = 0;
            TrackStarted?.Invoke(next);
        }
        else QueueEnded?.Invoke();
    }

    public void SetNext(string? path) => NextPath = path;
    public void Pause(bool paused) => Paused = paused;
    public void Stop() => Stopped = true;
    public void Seek(double seconds) => Position = seconds;
    public void Warn(string m) => Warning?.Invoke(m);
    public void Dispose() { }
}
