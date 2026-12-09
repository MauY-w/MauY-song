using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using MauY.Core;

namespace MauY.App;

/// <summary>Plein écran « en cours » : pochette, paroles qui défilent, fond aux couleurs de la pochette.</summary>
sealed class NowPlayingWindow : Window
{
    readonly MainViewModel vm;
    readonly DispatcherTimer clock = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    readonly GradientStop[] glows = new GradientStop[3], edges = new GradientStop[3];
    readonly Image cover = new() { Stretch = Stretch.Uniform };
    readonly TextBlock title = Text(30, FontWeights.Bold), artist = Text(19, FontWeights.Normal, 0.85);
    readonly StackPanel lines = new();
    readonly ScrollViewer scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false };
    readonly TextBlock note = Text(18, FontWeights.Normal, 0.7);
    readonly Slider seek = new() { Minimum = 0, Maximum = 1, IsMoveToPointEnabled = true, Focusable = false };
    readonly Button play;
    readonly CheckBox online;

    Lyrics? lyrics;
    CancellationTokenSource loading = new();
    string? shown;
    bool seeking;
    DateTime handsOff;   // l'utilisateur fait défiler lui-même : on ne le contrarie pas

    internal int LineCount => lines.Children.Count;
    internal int CurrentLine { get; private set; } = -1;

    public NowPlayingWindow(Window owner, MainViewModel vm)
    {
        this.vm = vm;
        Transparency.Follow(this, vm, () => vm.LyricsOpacity, nameof(MainViewModel.LyricsOpacity));
        Owner = owner;
        Title = L.T("MauY-song — en cours");
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowState = WindowState.Maximized;
        Foreground = Brushes.White;
        Background = new SolidColorBrush(Color.FromRgb(0x08, 0x0A, 0x10));

        var root = new Grid { ClipToBounds = true };
        Content = root;
        Glow(root, 0, HorizontalAlignment.Left, VerticalAlignment.Top, 17);
        Glow(root, 1, HorizontalAlignment.Right, VerticalAlignment.Center, 23);
        Glow(root, 2, HorizontalAlignment.Center, VerticalAlignment.Bottom, 29);

        var page = new Grid { Margin = new Thickness(60, 40, 60, 30) };
        page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        root.Children.Add(page);

        var left = new DockPanel { Margin = new Thickness(0, 0, 40, 0) };
        page.Children.Add(left);
        var under = new StackPanel();
        DockPanel.SetDock(under, Dock.Bottom);
        left.Children.Add(under);
        title.Margin = new Thickness(0, 18, 0, 0);
        under.Children.Add(title);
        under.Children.Add(artist);
        seek.Style = (Style)Application.Current.FindResource("Bar");
        seek.Margin = new Thickness(0, 14, 0, 4);
        under.Children.Add(seek);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        buttons.Children.Add(IconButton("", L.T("Précédent"), vm.Previous));
        play = IconButton("", L.T("Lecture / pause (Espace)"), vm.TogglePause);
        play.FontSize = 28;
        buttons.Children.Add(play);
        buttons.Children.Add(IconButton("", L.T("Suivant"), vm.Next));
        under.Children.Add(buttons);
        var art = new Grid();
        var none = Text(140, FontWeights.Normal, 0.25);
        none.Text = "♪";
        none.VerticalAlignment = VerticalAlignment.Center;
        art.Children.Add(none);
        art.Children.Add(cover);
        // La note ne se voit que sans pochette.
        cover.LayoutUpdated += (_, _) => { var v = cover.Source is null ? Visibility.Visible : Visibility.Hidden; if (none.Visibility != v) none.Visibility = v; };
        left.Children.Add(art);

        var right = new DockPanel();
        Grid.SetColumn(right, 1);
        page.Children.Add(right);
        online = new CheckBox
        {
            Content = L.T("Chercher en ligne les paroles manquantes (envoie titre, artiste, album et durée à lrclib.net)"),
            IsChecked = vm.OnlineLyricsEnabled, Focusable = false, Opacity = 0.7, FontSize = 12,
        };
        online.Click += (_, _) =>
        {
            vm.OnlineLyricsEnabled = online.IsChecked == true;
            Load(force: true);
        };
        DockPanel.SetDock(online, Dock.Bottom);
        right.Children.Add(online);
        note.VerticalAlignment = VerticalAlignment.Center;
        scroll.Content = lines;
        var middle = new Grid();
        middle.Children.Add(scroll);
        middle.Children.Add(note);
        right.Children.Add(middle);
        scroll.PreviewMouseWheel += (_, _) => handsOff = DateTime.UtcNow.AddSeconds(4);

        var close = IconButton("", L.T("Quitter le plein écran (Échap)"), Close);
        close.HorizontalAlignment = HorizontalAlignment.Right;
        close.VerticalAlignment = VerticalAlignment.Top;
        close.Margin = new Thickness(12);
        root.Children.Add(close);

        seek.PreviewMouseLeftButtonDown += (_, _) => seeking = true;
        seek.PreviewMouseLeftButtonUp += (_, _) => { vm.Seek(seek.Value * vm.Duration); seeking = false; };
        PreviewKeyDown += (_, e) =>
        {
            switch (e.Key)
            {
                case Key.Escape or Key.F11: Close(); break;
                case Key.Space: vm.TogglePause(); break;
                case Key.Left: vm.Seek(vm.Position - 5); break;
                case Key.Right: vm.Seek(vm.Position + 5); break;
                default: return;
            }
            e.Handled = true;
        };

        PropertyChangedEventHandler changed = (_, e) => { if (e.PropertyName == nameof(MainViewModel.Playing)) Load(); };
        vm.PropertyChanged += changed;
        clock.Tick += (_, _) => Tick();
        clock.Start();
        Closed += (_, _) =>
        {
            vm.PropertyChanged -= changed;
            clock.Stop();
            loading.Cancel();
        };
        Load(force: true);
    }

    static TextBlock Text(double size, FontWeight weight, double opacity = 1) => new()
    {
        FontSize = size, FontWeight = weight, Opacity = opacity, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
    };

    Button IconButton(string glyph, string tip, Action click)
    {
        var button = new Button { Content = glyph, ToolTip = tip, Style = (Style)Application.Current.FindResource("Icon"), Focusable = false };
        button.Click += (_, _) => click();
        return button;
    }

    // Une grande tache de couleur qui dérive lentement.
    void Glow(Grid root, int i, HorizontalAlignment h, VerticalAlignment v, int seconds)
    {
        glows[i] = new GradientStop(Palette.Default[i], 0);
        edges[i] = new GradientStop(Color.FromArgb(0, Palette.Default[i].R, Palette.Default[i].G, Palette.Default[i].B), 1);
        var move = new TranslateTransform();
        var spot = new Ellipse
        {
            Width = 1500, Height = 1500, Margin = new Thickness(-500), HorizontalAlignment = h, VerticalAlignment = v,
            Fill = new RadialGradientBrush { GradientStops = [glows[i], edges[i]] }, RenderTransform = move,
            IsHitTestVisible = false, CacheMode = new BitmapCache(0.25),   // flou de toute façon : peu de pixels
        };
        root.Children.Add(spot);
        void Drift(DependencyProperty axis, double distance, double duration)
        {
            var animation = new DoubleAnimation(-distance, distance, TimeSpan.FromSeconds(duration))
            {
                AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
            };
            Timeline.SetDesiredFrameRate(animation, 30);
            move.BeginAnimation(axis, animation);
        }
        Drift(TranslateTransform.XProperty, 260, seconds);
        Drift(TranslateTransform.YProperty, 180, seconds * 0.7);
    }

    async void Load(bool force = false)
    {
        var track = vm.Playing;
        if (!force && track?.Path == shown) return;
        shown = track?.Path;
        loading.Cancel();
        loading = new CancellationTokenSource();
        var ct = loading.Token;

        title.Text = track?.Title ?? "";
        artist.Text = track is null ? "" : L.T(track.Artist);
        lyrics = null;
        CurrentLine = -1;
        lines.Children.Clear();
        scroll.ScrollToVerticalOffset(0);
        note.Text = track is null ? L.T("Rien en cours de lecture.") : L.T("Recherche des paroles…");
        if (track is null) { cover.Source = null; Paint(Palette.Default); return; }

        try
        {
            var image = await Task.Run(() => CoverImage.Decode(Covers.For(track.Path), 900) as BitmapSource, ct);
            if (ct.IsCancellationRequested) return;
            cover.Source = image;
            Paint(Palette.From(image is null ? null : new TransformedBitmap(image, new ScaleTransform(48.0 / image.PixelWidth, 48.0 / image.PixelWidth))));

            var found = await vm.FindLyricsAsync(track, ct);
            if (!ct.IsCancellationRequested) Show(found);
        }
        catch (OperationCanceledException) { }
    }

    void Paint(Color[] colors)
    {
        var time = TimeSpan.FromSeconds(1.2);
        for (int i = 0; i < 3; i++)
        {
            glows[i].BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(colors[i], time));
            edges[i].BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(Color.FromArgb(0, colors[i].R, colors[i].G, colors[i].B), time));
        }
    }

    void Show(Lyrics? found)
    {
        lyrics = found;
        note.Text = found is null ? L.T("Pas de paroles pour ce titre.\nAjoute un fichier .lrc du même nom à côté de la musique.") : "";
        if (found is null) return;
        var space = found.Synced ? SystemParameters.PrimaryScreenHeight * 0.35 : 20;
        lines.Margin = new Thickness(0, space, 0, space);   // pour centrer aussi la première et la dernière ligne
        foreach (var line in found.Lines)
        {
            var text = Text(found.Synced ? 30 : 21, FontWeights.SemiBold, found.Synced ? 0.35 : 0.9);
            text.Text = found.Synced && line.Text.Length == 0 ? "♪" : line.Text;
            text.Margin = new Thickness(0, 8, 0, 8);
            if (line.Time is { } time)
            {
                text.Cursor = Cursors.Hand;
                text.Background = Brushes.Transparent;
                text.MouseLeftButtonUp += (_, _) => { handsOff = default; vm.Seek(time.TotalSeconds); };
            }
            lines.Children.Add(text);
        }
    }

    void Tick()
    {
        var duration = vm.Playing is null ? 0 : vm.Duration;
        var position = duration > 0 ? vm.Position : 0;
        if (!seeking) seek.Value = duration > 0 ? position / duration : 0;
        var glyph = vm.Playing is not null && !vm.IsPaused ? "" : "";
        if (!Equals(play.Content, glyph)) play.Content = glyph;

        if (lyrics is not { Synced: true }) return;
        var index = lyrics.IndexAt(TimeSpan.FromSeconds(position));
        if (index != CurrentLine)
        {
            Light(CurrentLine, 0.35);
            CurrentLine = index;
            Light(index, 1);
        }
        if (DateTime.UtcNow < handsOff || lines.Children.Count == 0 || scroll.ViewportHeight <= 0) return;
        var line = (FrameworkElement)lines.Children[Math.Max(0, index)];
        var target = line.TranslatePoint(new Point(0, line.ActualHeight / 2), lines).Y + lines.Margin.Top - scroll.ViewportHeight / 2;
        var gap = Math.Clamp(target, 0, scroll.ScrollableHeight) - scroll.VerticalOffset;
        if (Math.Abs(gap) > 0.5) scroll.ScrollToVerticalOffset(scroll.VerticalOffset + gap * 0.18);
    }

    void Light(int index, double opacity)
    {
        if (index >= 0 && index < lines.Children.Count)
            lines.Children[index].BeginAnimation(OpacityProperty, new DoubleAnimation(opacity, TimeSpan.FromMilliseconds(250)));
    }
}
