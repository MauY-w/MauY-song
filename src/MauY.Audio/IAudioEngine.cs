namespace MauY.Audio;

public record AudioDevice(string Id, string Name);

public record OutputState(
    bool Exclusive, int SourceRate, int OutputRate, string SourceFormat, string OutputFormat,
    int SourceChannels, int OutputChannels);

public interface IAudioEngine : IDisposable
{
    void Load(string path, bool paused = false, double startSeconds = 0);
    /// <summary>Titre à enchaîner sans blanc (null : aucun).</summary>
    void SetNext(string? path);
    void Pause(bool paused);
    void Stop();
    void Seek(double seconds);
    double Position { get; }
    double Duration { get; }
    double Volume { get; set; }
    bool Exclusive { get; set; }
    bool ReplayGain { get; set; }
    /// <summary>10 bandes (31 Hz à 16 kHz), en dB ; toutes à zéro : aucun filtre.</summary>
    IReadOnlyList<double> Equalizer { get; set; }
    /// <summary>Mélange doux des deux canaux, pour l'écoute au casque.</summary>
    bool Crossfeed { get; set; }
    string Device { get; set; }
    IReadOnlyList<AudioDevice> Devices { get; }
    OutputState? Output { get; }
    event Action<string>? TrackStarted;
    event Action? QueueEnded;
    event Action<string>? Warning;
}
