using MauY.Audio;
using Xunit.Abstractions;

namespace MauY.Tests;

/// <summary>Mesure ce qui sort réellement du moteur : sa sortie est écrite dans un fichier WAV.</summary>
public class AudioQualityTests(ITestOutputHelper log)
{
    readonly string dir = TestAudio.TempDir();

    static byte[] Noise(int bytes, int seed)
    {
        var data = new byte[bytes];
        new Random(seed).NextBytes(data);
        return data;
    }

    string Wav(string name, int rate, int bits, byte[] data, bool isFloat = false)
    {
        var path = Path.Combine(dir, name);
        using var w = new BinaryWriter(File.Create(path));
        w.Write("RIFF"u8); w.Write(36 + data.Length); w.Write("WAVEfmt "u8);
        w.Write(16); w.Write((short)(isFloat ? 3 : 1)); w.Write((short)2); w.Write(rate);
        w.Write(rate * bits / 4); w.Write((short)(bits / 4)); w.Write((short)bits);
        w.Write("data"u8); w.Write(data.Length); w.Write(data);
        return path;
    }

    static byte[] DataChunk(string wav)
    {
        var all = File.ReadAllBytes(wav);
        for (int i = 12; i + 8 <= all.Length;)
        {
            var size = BitConverter.ToInt32(all, i + 4);
            if (all.AsSpan(i, 4).SequenceEqual("data"u8))
                return all[(i + 8)..(i + 8 + Math.Min(size < 0 ? int.MaxValue / 2 : size, all.Length - i - 8))];
            i += 8 + size + (size & 1);
        }
        throw new InvalidDataException("pas de données");
    }

    byte[] Render(Dictionary<string, string>? options, params string[] files) => Render(options, _ => { }, files);

    byte[] Render(Dictionary<string, string>? options, Action<MpvEngine> setup, params string[] files)
    {
        var output = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".out.wav");
        var all = new Dictionary<string, string>(options ?? []) { ["ao-pcm-file"] = output };
        using (var engine = new MpvEngine("pcm", all))
        {
            var ended = new ManualResetEventSlim();
            engine.QueueEnded += ended.Set;
            setup(engine);
            engine.Load(files[0], paused: true);
            if (files.Length > 1) engine.SetNext(files[1]);
            engine.Pause(false);
            Assert.True(ended.Wait(15000));
        }
        return DataChunk(output);
    }

    [Fact]
    public void Un16BitsSortBitPourBit()
    {
        var data = Noise(44100 * 4, 1);
        Assert.Equal(data, Render(null, Wav("a.wav", 44100, 16, data)));
    }

    [Fact]
    public void Un16BitsFlacSortBitPourBit()
    {
        var data = Noise(44100 * 4, 2);
        var flac = FormatsTests.Encode(Wav("source.wav", 44100, 16, data), "a.flac", "flac");
        var result = Render(null, flac);
        Assert.Equal(data, result[..data.Length]);                     // la musique, à l'identique
        Assert.All(result[data.Length..], b => Assert.Equal(0, b));    // puis le bourrage du FLAC
    }

    [Fact]
    public void Un24BitsGardeSesVingtQuatreBits()
    {
        var data = Noise(96000 * 6 / 2, 3);
        var result = Render(null, Wav("h.wav", 96000, 24, data));
        var samples = result.Length / 4;   // mpv transporte le 24 bits dans 32 bits
        Assert.Equal(data.Length / 3, samples);
        for (int i = 0; i < samples; i++)
        {
            Assert.Equal(0, result[i * 4]);
            Assert.True(result.AsSpan(i * 4 + 1, 3).SequenceEqual(data.AsSpan(i * 3, 3)), $"échantillon {i}");
        }
    }

    [Fact]
    public void DeuxPistesSEnchainentSansUnEchantillonEnTrop()
    {
        var a = Noise(44100 * 2, 4);
        var b = Noise(44100 * 2, 5);
        Assert.Equal([.. a, .. b], Render(null, Wav("a.wav", 44100, 16, a), Wav("b.wav", 44100, 16, b)));
    }

    [Fact]
    public void EnExclusifUn16BitsPartSur32BitsSansEtreModifie()
    {
        var data = Noise(44100 * 4, 6);
        var result = Render(null, e => e.Exclusive = true, Wav("a.wav", 44100, 16, data));
        Assert.Equal(data.Length * 2, result.Length);
        for (int i = 0; i < data.Length / 2; i++)
        {
            Assert.Equal(0, BitConverter.ToUInt16(result, i * 4));
            Assert.Equal(BitConverter.ToInt16(data, i * 2), BitConverter.ToInt16(result, i * 4 + 2));
        }
    }

    [Fact]
    public void BaisserLeVolumeEnExclusifGardeLaPrecision()
    {
        var data = Noise(44100 * 4, 7);
        var result = Render(null, e => { e.Exclusive = true; e.Volume = 37; }, Wav("a.wav", 44100, 16, data));
        Assert.Equal(data.Length * 2, result.Length);   // 32 bits : rien n'est arrondi à 16
        Assert.Contains(Enumerable.Range(0, 1000), i => BitConverter.ToUInt16(result, i * 4) != 0);
    }

    // Niveau (en dB) d'une sinusoïde après le moteur, réglé par « setup ».
    double LevelOf(int hertz, Action<MpvEngine> setup)
    {
        var floats = new float[48000 * 2];
        for (int i = 0; i < 48000; i++)
            floats[2 * i] = floats[2 * i + 1] = (float)(0.25 * Math.Sin(2 * Math.PI * hertz * i / 48000));
        var data = new byte[floats.Length * 4];
        Buffer.BlockCopy(floats, 0, data, 0, data.Length);
        var result = Render(new() { ["audio-format"] = "float" }, setup, Wav($"s{hertz}.wav", 48000, 32, data, isFloat: true));
        double sum = 0;
        for (int n = 12000; n < 36000; n++) sum += Math.Pow(BitConverter.ToSingle(result, n * 8), 2);
        return 20 * Math.Log10(Math.Sqrt(sum / 24000 * 2) / 0.25);
    }

    [Fact]
    public void LEgaliseurRenforceUneBandeSansJamaisSaturer()
    {
        var gains = new double[10];
        gains[5] = 6;   // 1 kHz
        // Préampli automatique de -6 dB : la bande renforcée revient à 0 dB, le reste baisse.
        Assert.InRange(LevelOf(1000, e => e.Equalizer = gains), -0.4, 0.2);
        Assert.InRange(LevelOf(8000, e => e.Equalizer = gains), -6.4, -5.4);
    }

    [Fact]
    public void UnEgaliseurAPlatNeToucheAuSonEnRien()
    {
        var data = Noise(44100 * 4, 8);
        Assert.Equal(data, Render(null, e => { e.Equalizer = new double[10]; e.Crossfeed = false; }, Wav("a.wav", 44100, 16, data)));
    }

    [Fact]
    public void LeCrossfeedMelangeUnPeuLesDeuxOreilles()
    {
        var data = new byte[44100 * 4];
        for (int i = 0; i < 44100; i++)   // un son à gauche seulement
            BitConverter.TryWriteBytes(data.AsSpan(i * 4), (short)(8000 * Math.Sin(2 * Math.PI * 300 * i / 44100)));
        var result = Render(new() { ["audio-format"] = "s16" }, e => e.Crossfeed = true, Wav("g.wav", 44100, 16, data));
        Assert.Contains(Enumerable.Range(4000, 2000), i => Math.Abs((int)BitConverter.ToInt16(result, i * 4 + 2)) > 200);
    }

    // Quand la carte impose une autre fréquence (mode partagé), le rééchantillonnage doit rester inaudible.
    [Theory]
    [InlineData(1000)]
    [InlineData(19000)]
    public void LeReechantillonnageEstTransparent(int hertz)
    {
        var floats = new float[44100 * 2 * 2];
        for (int i = 0; i < floats.Length / 2; i++)
            floats[2 * i] = floats[2 * i + 1] = (float)(0.5 * Math.Sin(2 * Math.PI * hertz * i / 44100));
        var data = new byte[floats.Length * 4];
        Buffer.BlockCopy(floats, 0, data, 0, data.Length);

        var result = Render(new() { ["audio-samplerate"] = "48000", ["audio-format"] = "float" },
            Wav("sine.wav", 44100, 32, data, isFloat: true));

        // Ajuste la sinusoïde idéale (loin des bords), puis mesure tout ce qui n'est pas elle.
        int from = 4800, count = 48000;
        double ss = 0, sc = 0, cc = 0, ys = 0, yc = 0;
        for (int n = from; n < from + count; n++)
        {
            double y = BitConverter.ToSingle(result, n * 8), w = 2 * Math.PI * hertz * n / 48000;
            double s = Math.Sin(w), c = Math.Cos(w);
            ss += s * s; sc += s * c; cc += c * c; ys += y * s; yc += y * c;
        }
        double det = ss * cc - sc * sc, sa = (ys * cc - yc * sc) / det, ca = (yc * ss - ys * sc) / det;
        double error = 0, signal = 0;
        for (int n = from; n < from + count; n++)
        {
            double y = BitConverter.ToSingle(result, n * 8), w = 2 * Math.PI * hertz * n / 48000;
            double fit = sa * Math.Sin(w) + ca * Math.Cos(w);
            error += (y - fit) * (y - fit);
            signal += fit * fit;
        }
        double noise = 10 * Math.Log10(error / signal);
        double level = 20 * Math.Log10(Math.Sqrt(sa * sa + ca * ca) / 0.5);
        log.WriteLine($"{hertz} Hz : défauts {noise:0.0} dB, niveau {level:0.000} dB");
        Assert.True(noise < -125, $"défauts à {noise:0.0} dB");
        Assert.InRange(level, -0.01, 0.01);
    }
}
