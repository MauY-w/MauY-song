using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MauY.Core;

namespace MauY.App;

/// <summary>&lt;Image local:CoverImage.Path="…"/&gt; : charge la pochette en arrière-plan.</summary>
public static class CoverImage
{
    static readonly Dictionary<string, Task<ImageSource?>> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static readonly DependencyProperty PathProperty = DependencyProperty.RegisterAttached(
        "Path", typeof(string), typeof(CoverImage), new PropertyMetadata(null, Changed));

    /// <summary>Largeur de décodage en pixels : inutile de garder 600 px pour une vignette.</summary>
    public static readonly DependencyProperty SizeProperty = DependencyProperty.RegisterAttached(
        "Size", typeof(int), typeof(CoverImage), new PropertyMetadata(128));

    public static void SetSize(DependencyObject o, int value) => o.SetValue(SizeProperty, value);
    public static int GetSize(DependencyObject o) => (int)o.GetValue(SizeProperty);

    public static void SetPath(DependencyObject o, string? value) => o.SetValue(PathProperty, value);
    public static string? GetPath(DependencyObject o) => (string?)o.GetValue(PathProperty);

    static async void Changed(DependencyObject o, DependencyPropertyChangedEventArgs e)
    {
        var image = (Image)o;
        image.Source = null;
        if (e.NewValue is not string path) return;
        var size = GetSize(image);
        var key = $"{size}|{path}";
        if (!Cache.TryGetValue(key, out var load))
        {
            if (Cache.Count > 600) Cache.Clear();
            Cache[key] = load = Task.Run(() => Decode(Covers.For(path), size));
        }
        var waited = !load.IsCompleted;
        var source = await load;
        if (GetPath(image) != path) return;   // la ligne a pu être recyclée
        image.Source = source;
        // Fondu pour la grande pochette, et pour les vignettes qui arrivent en retard.
        if (waited || size > 128)
            image.BeginAnimation(UIElement.OpacityProperty,
                new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
    }

    public static ImageSource? Decode(byte[]? bytes, int width)
    {
        if (bytes is null) return null;
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = width;
            bitmap.StreamSource = new MemoryStream(bytes);
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception) { return null; }
    }
}
