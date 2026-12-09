using System.Windows;
using System.Windows.Controls;
using MauY.Audio;
using MauY.Core;
using Microsoft.Win32;

namespace MauY.App;

/// <summary>Base commune : petite fenêtre centrée, contenu empilé.</summary>
abstract class ToolWindow : Window
{
    protected readonly StackPanel Panel = new() { Margin = new Thickness(18) };

    protected ToolWindow(Window owner, string title, double width)
    {
        Owner = owner;
        Title = title;
        Width = width;
        SizeToContent = SizeToContent.Height;
        MaxHeight = SystemParameters.WorkArea.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = new ScrollViewer { Content = Panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    protected TextBlock Text(string text, double opacity = 1)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Opacity = opacity, Margin = new Thickness(0, 0, 0, 8) };
        Panel.Children.Add(block);
        return block;
    }

    protected StackPanel Buttons(params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        foreach (var b in buttons)
        {
            b.MinWidth = 100;
            b.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(b);
        }
        Panel.Children.Add(row);
        return row;
    }
}

sealed class PropertiesWindow : ToolWindow
{
    public PropertiesWindow(Window owner, MainViewModel vm, IReadOnlyList<Track> tracks) : base(owner, L.T("Propriétés"), 520)
    {
        var first = tracks[0];
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        Panel.Children.Add(grid);

        // Champ commun aux titres choisis, vide s'ils diffèrent ; seul un champ retouché est écrit.
        Func<string?> Field(string label, Func<Track, string> read)
        {
            var values = tracks.Select(read).Distinct().ToList();
            var initial = values.Count == 1 ? values[0] : "";
            var box = new TextBox { Text = initial, Margin = new Thickness(0, 2, 0, 2) };
            if (values.Count > 1) box.ToolTip = L.T("Valeurs différentes : laisse vide pour ne rien changer.");
            var name = new TextBlock { Text = values.Count > 1 ? L.F("{0} (divers)", label) : label, VerticalAlignment = VerticalAlignment.Center };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(name, grid.RowDefinitions.Count - 1);
            Grid.SetRow(box, grid.RowDefinitions.Count - 1);
            Grid.SetColumn(box, 1);
            grid.Children.Add(name);
            grid.Children.Add(box);
            return () => box.Text == initial ? null : box.Text.Trim();
        }

        static string N(int n) => n > 0 ? n.ToString() : "";
        var title = tracks.Count == 1 ? Field(L.T("Titre"), t => t.Title) : () => null;
        var artist = Field(L.T("Artiste"), t => t.Artist);
        var albumArtist = Field(L.T("Artiste de l'album"), t => t.AlbumArtist);
        var album = Field(L.T("Album"), t => t.Album);
        var genre = Field(L.T("Genre"), t => t.Genre);
        var year = Field(L.T("Année"), t => N(t.Year));
        var number = tracks.Count == 1 ? Field(L.T("Piste"), t => N(t.Number)) : () => null;
        var disc = Field(L.T("Disque"), t => N(t.Disc));

        if (tracks.Count == 1)
            Text($"\n{first.Codec} · {first.Bitrate} kbps · {first.SampleRate} Hz · {MainViewModel.Time(first.Duration.TotalSeconds)}" +
                 " · " + L.F("{0} écoute(s)", first.Plays) + "\n" + first.Path, 0.65);

        var save = new Button { Content = tracks.Count == 1 ? L.T("Enregistrer") : L.F("Enregistrer ({0} fichiers)", tracks.Count), IsDefault = true };
        var cancel = new Button { Content = L.T("Fermer"), IsCancel = true };
        Text(L.T("Enregistrer modifie les fichiers audio (les tags seulement, pas le son)."), 0.65).Margin = new Thickness(0, 10, 0, 0);
        Buttons(save, cancel);

        save.Click += (_, _) =>
        {
            static int? Parse(string? text) => text is null ? null : int.TryParse(text, out var n) ? n : 0;
            var changes = new TagChanges(title(), artist(), albumArtist(), album(), genre(), Parse(year()), Parse(number()), Parse(disc()));
            if (changes != new TagChanges())
            {
                var errors = vm.EditTags(tracks, changes);
                if (errors.Count > 0)
                    MessageBox.Show(this, string.Join("\n", errors.Take(10)), L.T("Certains fichiers n'ont pas pu être modifiés"));
            }
            Close();
        };
    }
}

sealed class ConvertWindow : ToolWindow
{
    public ConvertWindow(Window owner, IReadOnlyList<Track> tracks) : base(owner, L.T("Convertir"), 520)
    {
        Text(tracks.Count == 1 ? tracks[0].Title : L.F("{0} titres", tracks.Count));
        var format = new ComboBox
        {
            ItemsSource = Converter.Formats.Select(f => $"{f.Name} — {L.T(f.Description)}").ToList(),
            SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 8),
        };
        Panel.Children.Add(format);

        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "MauY-song conversions");
        var where = Text(L.F("Dans : {0}", folder), 0.75);
        var choose = new Button { Content = L.T("Choisir le dossier…") };
        Panel.Children.Add(choose);
        choose.Click += (_, _) =>
        {
            var dialog = new OpenFolderDialog { Title = L.T("Dossier des fichiers convertis") };
            if (dialog.ShowDialog(this) != true) return;
            folder = dialog.FolderName;
            where.Text = L.F("Dans : {0}", folder);
        };

        var progress = new ProgressBar { Maximum = tracks.Count, Height = 6, Margin = new Thickness(0, 14, 0, 4) };
        Panel.Children.Add(progress);
        var status = Text(L.T("Les fichiers d'origine ne sont pas touchés."), 0.65);
        var go = new Button { Content = L.T("Convertir"), IsDefault = true };
        var close = new Button { Content = L.T("Fermer"), IsCancel = true };
        Buttons(go, close);

        var cancel = new CancellationTokenSource();
        Closed += (_, _) => cancel.Cancel();
        go.Click += async (_, _) =>
        {
            go.IsEnabled = choose.IsEnabled = format.IsEnabled = false;
            var chosen = Converter.Formats[format.SelectedIndex];
            var failed = new List<string>();
            try
            {
                for (int i = 0; i < tracks.Count; i++)
                {
                    status.Text = $"{i + 1} / {tracks.Count} : {tracks[i].Title}";
                    try { await Converter.ConvertAsync(tracks[i].Path, folder, chosen, cancel.Token); }
                    catch (OperationCanceledException) { return; }
                    catch (Exception) { failed.Add(Path.GetFileName(tracks[i].Path)); }
                    progress.Value = i + 1;
                }
                status.Text = failed.Count == 0 ? L.T("Terminé.") : L.F("Terminé, sauf : {0}", string.Join(", ", failed.Take(8)));
            }
            finally { choose.IsEnabled = format.IsEnabled = go.IsEnabled = true; }
        };
    }
}

sealed class EqualizerWindow : ToolWindow
{
    public EqualizerWindow(Window owner, MainViewModel vm) : base(owner, L.T("Égaliseur"), 560)
    {
        var sliders = new List<Slider>();
        var row = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
        var filling = true;   // construire les curseurs ne doit rien régler
        foreach (var (hertz, i) in MpvEngine.Bands.Select((h, i) => (h, i)))
        {
            var value = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, FontSize = 11 };
            var slider = new Slider
            {
                Orientation = Orientation.Vertical, Minimum = -12, Maximum = 12, Height = 190,
                TickFrequency = 1, IsSnapToTickEnabled = true, HorizontalAlignment = HorizontalAlignment.Center,
            };
            slider.ValueChanged += (_, _) =>
            {
                value.Text = slider.Value > 0 ? $"+{slider.Value:0}" : $"{slider.Value:0}";
                if (!filling) vm.SetEqualizer(sliders.Select(s => s.Value).ToList());
            };
            var column = new StackPanel();
            column.Children.Add(value);
            column.Children.Add(slider);
            column.Children.Add(new TextBlock { Text = hertz >= 1000 ? $"{hertz / 1000}k" : hertz.ToString(), HorizontalAlignment = HorizontalAlignment.Center, FontSize = 11 });
            sliders.Add(slider);
            row.Children.Add(column);
            slider.Value = 1;               // force l'affichage de la valeur, même nulle
        }
        Panel.Children.Add(row);

        void Fill(IReadOnlyList<double> gains)
        {
            filling = true;
            for (int i = 0; i < sliders.Count; i++) sliders[i].Value = gains[i];
            filling = false;
        }
        Fill(vm.Equalizer.ToList());

        var crossfeed = new CheckBox { Content = L.T("Crossfeed (écoute au casque : adoucit la séparation gauche / droite)"), IsChecked = vm.Crossfeed, Margin = new Thickness(0, 12, 0, 0) };
        crossfeed.Click += (_, _) => vm.Crossfeed = crossfeed.IsChecked == true;
        Panel.Children.Add(crossfeed);
        Text(L.T("Tout à zéro et sans crossfeed, le son n'est pas touché."), 0.65).Margin = new Thickness(0, 8, 0, 0);

        var flat = new Button { Content = L.T("Remettre à plat") };
        flat.Click += (_, _) =>
        {
            var zero = new double[10];
            Fill(zero);
            vm.SetEqualizer(zero);
        };
        Buttons(flat, new Button { Content = L.T("Fermer"), IsCancel = true });
    }
}

sealed class ImportReportWindow : ToolWindow
{
    public ImportReportWindow(Window owner, IReadOnlyList<Imported> lists) : base(owner, L.T("Import terminé"), 560)
    {
        var report = new System.Text.StringBuilder();
        foreach (var list in lists)
        {
            report.AppendLine(L.F("{0} : {1} trouvé(s), {2} manquant(s)", L.T(list.Name), list.Found, list.Missing.Count));
            foreach (var w in list.Missing)
                report.AppendLine(w.Artist.Length > 0 ? $"    {w.Artist} - {w.Title}" : $"    {w.Title}");
        }
        Text(lists.Any(l => l.Found > 0)
            ? L.T("Les titres que tu possèdes sont dans de nouvelles playlists.")
            : L.T("Aucun de ces titres n'est dans ta bibliothèque."));
        Panel.Children.Add(new TextBox
        {
            Text = report.ToString(), IsReadOnly = true, Height = 320, TextWrapping = TextWrapping.NoWrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        });
    }
}
