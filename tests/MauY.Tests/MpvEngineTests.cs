using System.Collections.Concurrent;
using MauY.Audio;

namespace MauY.Tests;

[CollectionDefinition("carte son", DisableParallelization = true)]
public class SoundCard;

// Certains tests ouvrent la vraie carte son : ils tournent seuls, sinon ils se gênent.
[Collection("carte son")]
public sealed class MpvEngineTests : IDisposable
{
    readonly MpvEngine engine = new("null");
    readonly BlockingCollection<string> events = [];
    readonly string dir = TestAudio.TempDir();

    public MpvEngineTests()
    {
        engine.TrackStarted += p => events.Add("start " + Path.GetFileName(p));
        engine.QueueEnded += () => events.Add("end");
        engine.Warning += _ => events.Add("warning");
    }

    string Next() => events.TryTake(out var e, TimeSpan.FromSeconds(8)) ? e : "rien";

    [Fact]
    public void LitUnWavEtSignaleLaFin()
    {
        engine.Load(TestAudio.Wav(dir, "a.wav", seconds: 0.5));
        Assert.Equal("start a.wav", Next());
        Assert.Equal("end", Next());
    }

    [Fact]
    public void EnchaineLeSuivant()
    {
        engine.Load(TestAudio.Wav(dir, "a.wav", seconds: 0.5));
        engine.SetNext(TestAudio.Wav(dir, "b.wav", seconds: 0.5));
        Assert.Equal(["start a.wav", "start b.wav", "end"], new[] { Next(), Next(), Next() });
    }

    [Fact]
    public void LeSuivantPeutEtreRetire()
    {
        engine.Load(TestAudio.Wav(dir, "a.wav", seconds: 0.5));
        engine.SetNext(TestAudio.Wav(dir, "b.wav", seconds: 0.5));
        engine.SetNext(null);
        Assert.Equal(["start a.wav", "end"], new[] { Next(), Next() });
    }

    [Fact]
    public void CheminExotique()
    {
        engine.Load(TestAudio.Wav(dir, "été l'[1] 🎵, \"x\".wav".Replace("\"", ""), seconds: 0.5));
        Assert.StartsWith("start été", Next());
    }

    [Fact]
    public void FichierIllisible()
    {
        engine.Load(TestAudio.Junk(dir, "casse.flac"));
        Assert.Equal("warning", Next());
        Assert.Equal("end", Next());
    }

    [Fact]
    public void PositionDureeEtReprise()
    {
        engine.Load(TestAudio.Wav(dir, "a.wav", seconds: 5), paused: true, startSeconds: 2);
        Assert.Equal("start a.wav", Next());
        SpinWait.SpinUntil(() => engine.Position >= 1.9, 3000);
        Assert.InRange(engine.Position, 1.9, 2.1);
        Assert.InRange(engine.Duration, 4.9, 5.1);
        Assert.Equal(44100, engine.Output?.SourceRate ?? 44100);
    }

    [Fact]
    public void ReglagesConserves()
    {
        engine.Volume = 40;
        engine.ReplayGain = true;
        Assert.Equal(40, engine.Volume);
        Assert.True(engine.ReplayGain);
        Assert.Equal("Sortie par défaut de Windows", engine.Devices.Single(d => d.Id == "auto").Name);
    }

    [Fact]
    public void QuitterLeModeExclusifNeForcePlusLEntier32Bits()
    {
        using var engine = new MpvEngine("null");
        engine.Exclusive = true;
        engine.Exclusive = false;
        engine.Load(TestAudio.Wav(dir, "a.wav", seconds: 3));
        Assert.True(SpinWait.SpinUntil(() => engine.Output is not null, 8000));
        Assert.Equal("float", engine.Output!.OutputFormat);
    }

    [Fact]
    public void SortieDebrancheeRepasseEnPartageSurLaSortieParDefaut()
    {
        using var real = new MpvEngine(); // WASAPI, fichier silencieux
        var ended = new ManualResetEventSlim();
        var warnings = new ConcurrentQueue<string>();
        real.Warning += warnings.Enqueue;
        real.QueueEnded += ended.Set;
        real.Exclusive = true;
        real.Device = "wasapi/{00000000-0000-0000-0000-000000000000}";
        real.Load(TestAudio.Wav(dir, "a.wav", seconds: 0.5));
        Assert.True(SpinWait.SpinUntil(() => !real.Exclusive && real.Device == "auto", 8000),
            "avertissements : " + string.Join(" | ", warnings));
        Assert.NotEmpty(warnings);
        Assert.True(ended.Wait(8000));
    }

    [Fact]
    public void LaRepriseEnPauseResteEnPauseSiLaSortieChange()
    {
        using var real = new MpvEngine();
        var ended = new ManualResetEventSlim();
        real.QueueEnded += ended.Set;
        real.Device = "wasapi/{00000000-0000-0000-0000-000000000000}";
        real.Load(TestAudio.Wav(dir, "a.wav", seconds: 0.5), paused: true);
        Assert.True(SpinWait.SpinUntil(() => real.Device == "auto", 8000));
        Assert.False(ended.Wait(2000)); // en pause : le titre ne doit pas défiler
        Assert.InRange(real.Position, 0, 0.45); // le tampon audio de mpv, pas un défilement
        real.Pause(false);
        Assert.True(ended.Wait(8000)); // et il se lit normalement sur la sortie par défaut
    }

    public void Dispose() => engine.Dispose();
}
