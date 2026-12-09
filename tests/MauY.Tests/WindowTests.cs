using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using MauY.App;
using MauY.Audio;
using MauY.Core;

namespace MauY.Tests;

/// <summary>Ouvre les vraies fenêtres (hors écran) avec le vrai moteur sur une sortie muette.</summary>
public class WindowTests
{
    static void Pump(int ms = 150)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(ms), DispatcherPriority.Background,
            (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);
        Dispatcher.PushFrame(frame);
        timer.Stop();
    }

    static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var deeper in Descendants<T>(child)) yield return deeper;
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool GetLayeredWindowAttributes(nint window, out uint key, out byte alpha, out uint flags);

    static int Alpha(Window w) =>
        GetLayeredWindowAttributes(new System.Windows.Interop.WindowInteropHelper(w).Handle, out _, out var alpha, out _) ? alpha : -1;

    [Fact]
    public void ToutesLesFenetresSOuvrentEtNeChangentRienToutesSeules()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { Run(); }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new Exception(failure.ToString());
    }

    static void Run()
    {
        var dir = TestAudio.TempDir();
        var music = Path.Combine(dir, "m");
        var a = TestAudio.Wav(music, "a.wav", seconds: 3);
        TestAudio.Wav(music, "b.wav", seconds: 3);
        var db = Path.Combine(dir, "library.db");

        // Comme dans la vraie application : les « await » reviennent sur le thread d'interface.
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        SmoothScrollTests.LaMoletteGlisseJusquALaCible();

        // Surtout pas « new App() » : elle démarrerait le lecteur sur la vraie bibliothèque.
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources = (ResourceDictionary)Application.LoadComponent(new Uri("/MauY-song;component/Theme.xaml", UriKind.Relative));
        using var engine = new MpvEngine("null");
        using var library = new Library(db);
        library.AddFolder(music);
        Task.Run(() => library.ScanAsync()).Wait();
        var vm = new MainViewModel(engine, library, db, x => Dispatcher.CurrentDispatcher.BeginInvoke(x));

        var window = new MainWindow(vm) { Left = -3000, WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false };
        window.Show();
        Pump();
        vm.Play(vm.Visible[0]);
        Pump(400);
        Assert.Equal(2, ((ListView)window.FindName("TrackList")).Items.Count);

        var filters = (ToggleButton)window.FindName("FilterButton");
        filters.IsChecked = true;
        filters.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Pump();
        Assert.Equal(2, ((ComboBox)window.FindName("AlbumBox")).Items.Count);   // « Tous » + « Album inconnu »

        var gains = new double[] { 0, 0, 4, 0, 0, 0, 0, 0, -3, 0 };
        vm.SetEqualizer(gains);
        var equalizer = new EqualizerWindow(window, vm);
        equalizer.Show();
        Pump();
        equalizer.Close();
        Assert.Equal(gains, vm.Equalizer);   // ouvrir la fenêtre ne doit rien régler

        foreach (var tool in new Window[]
                 {
                     new PropertiesWindow(window, vm, [vm.Visible[0]]),
                     new PropertiesWindow(window, vm, vm.Visible),
                     new ConvertWindow(window, vm.Visible),
                     new SettingsWindow(vm) { Owner = window },
                     new ImportReportWindow(window, [new Imported("L", 1, [new Wanted("A", "T")])]),
                 })
        {
            tool.Show();
            Pump();
            tool.Close();
        }

        // Plein écran : les paroles du fichier voisin, la ligne courante suit la position.
        File.WriteAllText(Path.ChangeExtension(vm.Playing!.Path, ".lrc"), "[00:00.00]un\n[00:01.00]deux\n[00:02.00]trois");
        vm.Play(vm.Playing);
        var full = new NowPlayingWindow(window, vm)
        { ShowActivated = false, WindowState = WindowState.Normal, Left = -3000, Top = 0, Width = 1200, Height = 700 };
        full.Show();
        Pump(500);
        Assert.Equal(3, full.LineCount);
        vm.Seek(1.5);
        Pump(500);
        Assert.Equal(1, full.CurrentLine);
        full.Close();

        var mini = window.ShowMini();
        Pump(300);
        Assert.True(mini.Topmost);
        Assert.False(window.IsVisible);

        // Volume, barre de temps et recherche dans le mini-lecteur.
        var sliders = Descendants<Slider>(mini).ToList();
        Assert.Equal(2, sliders.Count);   // le temps et le volume
        var volume = sliders.Single(s => s.Maximum == 100);
        volume.Value = 37;
        Pump();
        Assert.Equal(37, vm.Volume);
        vm.Volume = 80;
        Pump();
        Assert.Equal(80, volume.Value);
        vm.Volume = 100;
        var box = Descendants<TextBox>(mini).Single();
        var hits = Descendants<ListBox>(mini).Single();
        box.Text = "title:b";
        Pump();
        Assert.Single(hits.Items);
        var found = vm.Find("title:b", 5);
        vm.PlayList(found, found[0]);
        Pump(300);
        Assert.Equal(found[0].Path, vm.Playing!.Path); vm.Play(vm.Visible.Single(t => t.Path == a)); Pump(300);

        // Le panneau de mise à jour : installe, puis se ferme ; une erreur reste affichée.
        var worked = false;
        var offer = new UpdateWindow(window, 48, () => { worked = true; return Task.FromResult<string?>(null); }) { Left = -3000, WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false };
        offer.Show();
        var done = offer.InstallAsync();
        while (!done.IsCompleted) Pump(50);
        Assert.True(worked);
        Assert.True(offer.Installed);
        var broken = new UpdateWindow(window, 48, () => Task.FromResult<string?>("réseau coupé")) { Left = -3000, WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false };
        broken.Show();
        var failed = broken.InstallAsync();
        while (!failed.IsCompleted) Pump(50);
        Assert.False(broken.Installed);
        Assert.True(broken.IsVisible);
        broken.Close();
        // Chaque fenêtre a sa propre opacité.
        vm.MiniOpacity = 0.5;
        Pump();
        Assert.Equal(128, Alpha(mini));
        Assert.NotEqual(128, Alpha(window));
        Assert.Equal(1, vm.Opacity);
        var lyrics = new NowPlayingWindow(window, vm) { ShowActivated = false, WindowState = WindowState.Normal, Width = 800, Height = 500, Left = -3000, WindowStartupLocation = WindowStartupLocation.Manual };
        vm.LyricsOpacity = 0.6;
        lyrics.Show();
        Pump();
        Assert.Equal(153, Alpha(lyrics));
        Assert.Equal(128, Alpha(mini));   // le mini-lecteur ne bouge pas quand on règle les paroles
        lyrics.Close();
        vm.MiniOpacity = 1; vm.LyricsOpacity = 1;
        mini.Close();
        Pump();
        Assert.True(window.IsVisible);

        // La transparence doit atteindre Windows, pas seulement le réglage.
        vm.Opacity = 0.6;
        Pump();
        Assert.Equal(153, Alpha(window));
        vm.Opacity = 1;
        Pump();
        Assert.Equal(255, Alpha(window));
        vm.Opacity = 0.1;
        Assert.Equal(0.3, vm.Opacity);   // jamais invisible
        vm.Opacity = 1;

        // Le fichier en cours de lecture se laisse modifier avec le vrai moteur.
        var errors = vm.EditTags([vm.Visible.Single(t => t.Path == a)], new TagChanges(Title: "Renommé"));
        Pump(400);
        Assert.Empty(errors);
        Assert.Equal("Renommé", vm.Playing!.Title);
        window.Close();
    }
}
