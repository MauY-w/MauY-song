using System.Windows.Media;
using System.Windows.Media.Imaging;
using MauY.App;

namespace MauY.Tests;

public class PaletteTests
{
    static BitmapSource Image(params Color[] columns)
    {
        const int width = 40, height = 40;
        var pixels = new byte[width * height * 4];
        for (int i = 0; i < width * height; i++)
        {
            var c = columns[i % width * columns.Length / width];
            (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2], pixels[i * 4 + 3]) = (c.B, c.G, c.R, 255);
        }
        return BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
    }

    [Fact]
    public void ReprendLesCouleursDeLaPochetteAssezSombresPourLeTexte()
    {
        var colors = Palette.From(Image(Colors.Red, Colors.Blue));
        Assert.Equal(3, colors.Length);
        Assert.Contains(colors, c => c.R > 2 * c.B);
        Assert.Contains(colors, c => c.B > 2 * c.R);
        Assert.All(colors, c => Assert.True(Math.Max(c.R, Math.Max(c.G, c.B)) <= 150));
    }

    [Fact]
    public void SansPochetteOuEnNoirEtBlancGardeDesTeintesParDefaut()
    {
        Assert.Equal(Palette.Default, Palette.From(null));
        Assert.Equal(3, Palette.From(Image(Colors.Black, Colors.White)).Length);
    }
}
