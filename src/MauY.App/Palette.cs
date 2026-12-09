using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MauY.App;

/// <summary>Trois teintes tirées de la pochette, assombries pour que le texte reste lisible.</summary>
public static class Palette
{
    public static readonly Color[] Default =
        [Color.FromRgb(0x16, 0x5A, 0x6E), Color.FromRgb(0x4B, 0x2E, 0x7A), Color.FromRgb(0x12, 0x32, 0x66)];

    public static Color[] From(BitmapSource? cover)
    {
        if (cover is null) return Default;
        var small = new FormatConvertedBitmap(cover, PixelFormats.Bgra32, null, 0);
        int width = small.PixelWidth, height = small.PixelHeight;
        var pixels = new byte[width * height * 4];
        small.CopyPixels(pixels, width * 4, 0);

        // Les couleurs vives comptent plus que les gris ; douze familles de teintes.
        var weight = new double[12];
        var sum = new (double R, double G, double B)[12];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            double b = pixels[i], g = pixels[i + 1], r = pixels[i + 2];
            var max = Math.Max(r, Math.Max(g, b));
            var chroma = max - Math.Min(r, Math.Min(g, b));
            if (chroma < 30) continue;
            var hue = max == r ? (g - b) / chroma + 6 : max == g ? (b - r) / chroma + 2 : (r - g) / chroma + 4;
            var family = (int)Math.Round(hue * 2) % 12;
            var w = chroma * max;
            weight[family] += w;
            sum[family] = (sum[family].R + r * w, sum[family].G + g * w, sum[family].B + b * w);
        }

        var found = Enumerable.Range(0, 12).Where(f => weight[f] > 0).OrderByDescending(f => weight[f]).Take(3)
            .Select(f => Darken(sum[f].R / weight[f], sum[f].G / weight[f], sum[f].B / weight[f]))
            .ToList();
        if (found.Count == 0) return Default;
        while (found.Count < 3) found.Add(Darken(found[0].R * 0.6, found[0].G * 0.6, found[0].B * 0.6));
        return [.. found];
    }

    static Color Darken(double r, double g, double b)
    {
        var scale = Math.Min(1, 150 / Math.Max(1, Math.Max(r, Math.Max(g, b))));
        return Color.FromRgb((byte)(r * scale), (byte)(g * scale), (byte)(b * scale));
    }
}
