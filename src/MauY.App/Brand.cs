using System.Windows.Media;

namespace MauY.App;

/// <summary>Les couleurs de l'application (les mêmes que Theme.xaml), pour les fenêtres construites en code.</summary>
static class Brand
{
    public static readonly Color Accent = Color.FromRgb(0xFA, 0x2D, 0x48);
    public static readonly Color Surface = Color.FromRgb(0x1C, 0x1C, 0x1E);
    public static readonly Color Card = Color.FromRgb(0x2C, 0x2C, 0x2E);
    public static readonly Color Line = Color.FromRgb(0x3A, 0x3A, 0x3C);

    public static SolidColorBrush Brush(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
}
