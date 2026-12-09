using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using static MauY.Audio.MpvNative;

namespace MauY.Audio;

public sealed class MpvEngine : IAudioEngine
{
    readonly IntPtr mpv;
    readonly Thread events;
    readonly bool realOutput;
    volatile bool closing;
    bool ended;
    bool paused;
    bool recovering;
    string? current, next;
    bool exclusive, replayGain;
    double volume = 100;
    string device = "auto";

    public event Action<string>? TrackStarted;
    public event Action? QueueEnded;
    public event Action<string>? Warning;

    /// <param name="audioOutput">Sortie mpv ; « null » pour les tests, WASAPI sinon.</param>
    /// <param name="options">Options mpv supplémentaires.</param>
    public MpvEngine(string? audioOutput = null, IReadOnlyDictionary<string, string>? options = null)
    {
        mpv = mpv_create();
        if (mpv == IntPtr.Zero) throw new InvalidOperationException("Impossible de démarrer mpv.");
        foreach (var (name, value) in new[]
        {
            ("config", "no"), ("load-scripts", "no"), ("ytdl", "no"), ("terminal", "no"),
            ("vid", "no"), ("sid", "no"), ("audio-display", "no"), ("idle", "yes"),
            ("gapless-audio", "weak"), ("audio-fallback-to-null", "yes"), ("prefetch-playlist", "yes"), ("volume-max", "100"),
            // Si la carte impose une autre fréquence : rééchantillonneur SoX, réglage maximal.
            ("audio-swresample-o", "resampler=soxr,precision=28,cutoff=0.95"),
        })
            mpv_set_option_string(mpv, name, value);
        realOutput = audioOutput is null;
        mpv_set_option_string(mpv, "ao", audioOutput ?? "wasapi");
        foreach (var (name, value) in options ?? new Dictionary<string, string>())
            mpv_set_option_string(mpv, name, value);
        if (mpv_initialize(mpv) < 0) throw new InvalidOperationException("Impossible d'initialiser mpv.");
        mpv_observe_property(mpv, 0, "current-ao", 0);
        mpv_observe_property(mpv, 0, "idle-active", 0);
        events = new Thread(Loop) { IsBackground = true, Name = "mpv" };
        events.Start();
    }

    public void Load(string path, bool paused = false, double startSeconds = 0)
    {
        current = path;
        next = null;
        Set("start", startSeconds > 0 ? Number(startSeconds) : "none");
        Pause(paused);
        Command(mpv, "loadfile", path, "replace");
    }

    public void SetNext(string? path)
    {
        next = path;
        Command(mpv, "playlist-clear"); // garde le titre en cours
        if (path is not null) Command(mpv, "loadfile", path, "append");
    }

    public void Pause(bool value)
    {
        paused = value;
        Set("pause", value ? "yes" : "no");
    }

    public void Stop()
    {
        current = next = null;
        Command(mpv, "stop");
    }

    public void Seek(double seconds) => Command(mpv, "seek", Number(Math.Max(0, seconds)), "absolute");

    public double Position => Read("time-pos");
    public double Duration => Read("duration");

    public double Volume
    {
        get => volume;
        set { volume = Math.Clamp(value, 0, 100); Set("volume", Number(volume)); }
    }

    public bool Exclusive
    {
        get => exclusive;
        set
        {
            if (exclusive == value) return;
            exclusive = value;
            Set("audio-exclusive", value ? "yes" : "no");
            // En exclusif on parle à la carte en 32 bits : un 16 ou 24 bits y entre intact,
            // et le volume ou le ReplayGain ne sont pas arrondis à la précision du fichier.
            // mpv ne sait pas annuler ce réglage ; en partagé, le flottant est le format du mélangeur Windows.
            Set("audio-format", value ? "s32" : "float");
        }
    }

    public bool ReplayGain
    {
        get => replayGain;
        set { replayGain = value; Set("replaygain", value ? "album" : "no"); }
    }

    public static readonly IReadOnlyList<int> Bands = [31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];
    double[] equalizer = new double[10];
    bool crossfeed;

    public IReadOnlyList<double> Equalizer
    {
        get => equalizer;
        set
        {
            equalizer = Enumerable.Range(0, 10).Select(i => i < value.Count ? Math.Clamp(value[i], -12, 12) : 0).ToArray();
            ApplyFilters();
        }
    }

    public bool Crossfeed
    {
        get => crossfeed;
        set { crossfeed = value; ApplyFilters(); }
    }

    void ApplyFilters()
    {
        var filters = new List<string>();
        var boost = equalizer.Max();
        // Préampli : on baisse d'autant que la bande la plus renforcée, pour ne jamais saturer.
        if (boost > 0) filters.Add($"volume=-{Number(boost)}dB:precision=double");
        for (int i = 0; i < 10; i++)
            if (equalizer[i] != 0)
                filters.Add($"equalizer=f={Bands[i]}:t=o:w=1:g={Number(equalizer[i])}:r=f64");
        if (crossfeed) filters.Add("crossfeed=strength=0.3");
        Set("af", filters.Count == 0 ? "" : $"lavfi=[{string.Join(",", filters)}]");
    }

    public string Device
    {
        get => device;
        set { device = value; Set("audio-device", value); }
    }

    public IReadOnlyList<AudioDevice> Devices
    {
        get
        {
            var json = Get(mpv, "audio-device-list");
            if (json is null) return [];
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.EnumerateArray()
                .Select(d => (Id: d.GetProperty("name").GetString()!, Name: d.GetProperty("description").GetString()!))
                .Select(d => new AudioDevice(d.Id, d.Id == "auto" ? "Sortie par défaut de Windows" : d.Name))
                .ToList();
        }
    }

    public OutputState? Output
    {
        get
        {
            int sourceRate = (int)Read("audio-params/samplerate"), outRate = (int)Read("audio-out-params/samplerate");
            if (sourceRate == 0 || outRate == 0) return null;
            return new OutputState(exclusive, sourceRate, outRate,
                Get(mpv, "audio-params/format") ?? "", Get(mpv, "audio-out-params/format") ?? "",
                (int)Read("audio-params/channel-count"), (int)Read("audio-out-params/channel-count"));
        }
    }

    void Set(string name, string value) => mpv_set_property_string(mpv, name, value);

    double Read(string name) =>
        double.TryParse(Get(mpv, name), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0;

    static string Number(double d) => d.ToString("0.###", CultureInfo.InvariantCulture);

    void Loop()
    {
        while (!closing)
        {
            var e = Marshal.PtrToStructure<Event>(mpv_wait_event(mpv, 1));
            try { Handle(e); }
            catch (Exception ex) { Warning?.Invoke(ex.Message); }
            if (e.Id == Shutdown) break;
        }
    }

    void Handle(Event e)
    {
        switch (e.Id)
        {
            case StartFile:
                ended = false;
                break;
            case FileLoaded:
                Set("start", "none");
                current = Get(mpv, "path") ?? current;
                if (current == next) next = null;
                // Titre rouvert après une panne de sortie : ce n'est pas un nouveau titre.
                if (recovering) recovering = false;
                else if (current is not null) TrackStarted?.Invoke(current);
                break;
            case EndFile:
                var end = Marshal.PtrToStructure<EndFileData>(e.Data);
                ended = end.Reason is EndEof or EndError;
                if (end.Reason == EndError)
                    Warning?.Invoke($"Lecture impossible : {Path.GetFileName(current)}");
                break;
            case PropertyChange:
                // Sortie refusée ou débranchée : mpv se replie sur une sortie muette, le titre
                // reste en place (ni fin prématurée ni saut au suivant) et on répare ici.
                if (realOutput && Get(mpv, "current-ao") == "null") Recover();
                if (ended && Get(mpv, "idle-active") == "yes")
                {
                    ended = false;
                    QueueEnded?.Invoke();
                }
                break;
        }
    }

    // D'abord repasser en partagé ; la sortie par défaut si celle choisie manque.
    void Recover()
    {
        // Les deux se décident avant de toucher à quoi que ce soit : mpv rouvre la sortie aussitôt.
        bool leaveExclusive = exclusive;
        bool leaveDevice = device != "auto" && (!leaveExclusive || Devices.All(d => d.Id != device));
        if (!leaveExclusive && !leaveDevice)
        {
            Warning?.Invoke("Aucune sortie audio disponible.");
            return;
        }
        var position = Position;
        if (leaveExclusive)
        {
            Exclusive = false;
            Warning?.Invoke("Mode exclusif refusé par la sortie audio : passage en partagé.");
        }
        if (leaveDevice)
        {
            Device = "auto";
            Warning?.Invoke("Sortie audio indisponible : sortie par défaut utilisée.");
        }
        // Un changement fait pendant que mpv ouvre la sortie peut se perdre et figer la lecture :
        // on rouvre le titre au même endroit, avec les nouveaux réglages.
        if (current is null) return;
        var following = next;
        recovering = true;
        Load(current, paused, position);
        SetNext(following);
    }

    public void Dispose()
    {
        if (closing) return;
        closing = true;
        mpv_wakeup(mpv);
        events.Join(3000);
        mpv_terminate_destroy(mpv);
    }
}
