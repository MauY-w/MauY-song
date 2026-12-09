using MauY.Audio;

namespace MauY.Tests;

public class BitPerfectTests
{
    static readonly OutputState Ok = new(true, 44100, 44100, "s16", "s32", 2, 2);

    static void Reason(string? expected, OutputState? s, double volume = 100, bool rg = false)
    {
        var (intact, reason) = BitPerfect.Check(s, volume, rg);
        Assert.Equal(expected, reason);
        Assert.Equal(expected is null, intact);
    }

    [Fact] public void Intact() => Reason(null, Ok);
    [Fact] public void Rien() => Reason("Rien en lecture", null);
    [Fact] public void Partage() => Reason("Mode partagé", Ok with { Exclusive = false }, 50);
    [Fact] public void Volume() => Reason("Volume sous 100 %", Ok, 99);
    [Fact] public void Gain() => Reason("ReplayGain activé", Ok, rg: true);
    [Fact] public void Frequence() => Reason("Rééchantillonnage 44100 → 48000 Hz", Ok with { OutputRate = 48000 });
    [Fact] public void Canaux() => Reason("Canaux modifiés", Ok with { OutputChannels = 8 });
    [Fact] public void Precision() => Reason("Précision réduite", Ok with { SourceFormat = "s32", OutputFormat = "s16" });
    [Fact] public void FlottantVers24Bits() => Reason(null, Ok with { SourceFormat = "floatp", OutputFormat = "s32" });
}
