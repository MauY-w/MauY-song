namespace MauY.Audio;

public static class BitPerfect
{
    public static (bool Intact, string? Reason) Check(OutputState? s, double volume, bool replayGain)
    {
        string? reason =
            s is null ? "Rien en lecture" :
            !s.Exclusive ? "Mode partagé" :
            volume < 100 ? "Volume sous 100 %" :
            replayGain ? "ReplayGain activé" :
            s.SourceRate != s.OutputRate ? $"Rééchantillonnage {s.SourceRate} → {s.OutputRate} Hz" :
            s.SourceChannels != s.OutputChannels ? "Canaux modifiés" :
            Bits(s.OutputFormat) < Math.Min(Bits(s.SourceFormat), 24) ? "Précision réduite" :
            null;
        return (reason is null, reason);
    }

    // Formats mpv (suffixe « p » = planaire). Un flottant 32 bits porte 24 bits exacts.
    static int Bits(string format) => format.TrimEnd('p') switch
    {
        "u8" => 8,
        "s16" => 16,
        "float" => 24,
        "s32" => 32,
        "double" => 53,
        "s64" => 64,
        _ => 0,
    };
}
