using System.Runtime.InteropServices;
using MauY.Audio;
using MauY.Core;

namespace MauY.Tests;

/// <summary>Fabrique de vrais fichiers compressés avec mpv, puis les lit avec le lecteur.</summary>
public class FormatsTests
{
    [DllImport("libmpv-2")] static extern IntPtr mpv_create();
    [DllImport("libmpv-2")] static extern int mpv_initialize(IntPtr ctx);
    [DllImport("libmpv-2")] static extern int mpv_set_option_string(IntPtr ctx, string name, string value);
    [DllImport("libmpv-2")] static extern int mpv_command_string(IntPtr ctx, string args);
    [DllImport("libmpv-2")] static extern IntPtr mpv_wait_event(IntPtr ctx, double timeout);
    [DllImport("libmpv-2")] static extern void mpv_terminate_destroy(IntPtr ctx);

    internal static string Encode(string wav, string name, string codec)
    {
        var target = Path.Combine(Path.GetDirectoryName(wav)!, name);
        var ctx = mpv_create();
        mpv_set_option_string(ctx, "o", target);
        mpv_set_option_string(ctx, "oac", codec);
        Assert.True(mpv_initialize(ctx) >= 0);
        mpv_command_string(ctx, $"loadfile \"{wav.Replace('\\', '/')}\"");
        for (int i = 0; i < 200; i++)
            if (Marshal.ReadInt32(mpv_wait_event(ctx, 0.1)) == 7) break; // fin du fichier
        mpv_terminate_destroy(ctx);
        return target;
    }

    [Theory]
    [InlineData("a.flac", "flac")]
    [InlineData("a.mp3", "libmp3lame")]
    [InlineData("a.m4a", "aac")]
    [InlineData("a.mp4", "aac")]
    [InlineData("a.ogg", "libvorbis")]
    [InlineData("a.opus", "libopus")]
    [InlineData("a.wv", "wavpack")]
    [InlineData("a.aiff", "pcm_s16be")]
    public void LeFormatEstReconnuEtLu(string name, string codec)
    {
        var path = Encode(TestAudio.Wav(TestAudio.TempDir(), "source.wav", 48000, 0.5), name, codec);
        var track = TagReader.Read(path);
        Assert.NotNull(track);

        using var engine = new MpvEngine("null");
        var started = new ManualResetEventSlim();
        var ended = new ManualResetEventSlim();
        var warnings = new List<string>();
        engine.TrackStarted += _ => started.Set();
        engine.QueueEnded += ended.Set;
        engine.Warning += warnings.Add;
        engine.Load(path);
        Assert.True(started.Wait(8000) && ended.Wait(8000));
        Assert.Empty(warnings);
    }
}
