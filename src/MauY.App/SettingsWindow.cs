using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace MauY.App;

/// <summary>Les réglages, rangés en cartes : son, apparence, Discord et mises à jour, bibliothèque.</summary>
sealed class SettingsWindow : Window
{
    static readonly Color Teal = Color.FromRgb(0x4C, 0xD7, 0xC8);
    static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    readonly StackPanel page = new() { Margin = new Thickness(22, 18, 22, 10) };

    public SettingsWindow(MainViewModel vm)
    {
        Title = L.T("Réglages");
        Width = 580;
        MaxHeight = SystemParameters.WorkArea.Height * 0.92;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Foreground = Brushes.White;
        Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x1A, 0x1F));
        Content = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        page.Children.Add(new TextBlock { Text = L.T("Réglages"), FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 14) });

        Sound(vm);
        Appearance(vm);
        Online(vm);
        Library(vm);

        Closed += (_, _) => vm.SaveState();   // enregistre aussi les opacités et l'assombrissement
    }

    // ---------- Pièces communes ----------

    StackPanel Card(string glyph, string title)
    {
        var inside = new StackPanel();
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        header.Children.Add(new TextBlock
        {
            Text = glyph, FontFamily = Icons, FontSize = 17, Foreground = new SolidColorBrush(Teal),
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0),
        });
        header.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        inside.Children.Add(header);
        page.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x12, 0x26, 0x2C)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x24, 0x44, 0x4B)), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 14, 16, 14), Margin = new Thickness(0, 0, 0, 12),
            Child = inside,
        });
        return inside;
    }

    static TextBlock Label(string text, double top = 0) =>
        new() { Text = text, Margin = new Thickness(0, top, 0, 4), FontWeight = FontWeights.Medium };

    static TextBlock Hint(string text) =>
        new() { Text = text, Opacity = 0.6, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };

    /// <summary>Une ligne « nom — curseur — valeur ».</summary>
    static Grid SliderRow(string label, double min, double max, double value, Action<double> set, Func<double, string> show)
    {
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
        var name = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
        var slider = new Slider { Minimum = min, Maximum = max, Value = value, VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true };
        var number = new TextBlock { Text = show(value), TextAlignment = TextAlignment.Right, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center };
        slider.ValueChanged += (_, e) => { set(e.NewValue); number.Text = show(e.NewValue); };
        Grid.SetColumn(slider, 1);
        Grid.SetColumn(number, 2);
        grid.Children.Add(name);
        grid.Children.Add(slider);
        grid.Children.Add(number);
        return grid;
    }

    static string Percent(double v) => $"{Math.Round(v * 100)} %";

    static CheckBox Check(string text, bool on, Action<bool> set, string? tip = null, double top = 6)
    {
        var box = new CheckBox { Content = text, IsChecked = on, Margin = new Thickness(0, top, 0, 0), ToolTip = tip };
        box.Click += (_, _) => set(box.IsChecked == true);
        return box;
    }

    // ---------- Cartes ----------

    void Sound(MainViewModel vm)
    {
        var card = Card("", L.T("Son"));
        card.Children.Add(Label(L.T("Sortie audio")));
        var devices = new ComboBox
        {
            ItemsSource = vm.Devices.Select(x => x with { Name = L.T(x.Name) }).ToList(), DisplayMemberPath = "Name", SelectedValuePath = "Id",
            SelectedValue = vm.Device, HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        devices.SelectionChanged += (_, _) => { if (devices.SelectedValue is string id) vm.Device = id; };
        card.Children.Add(devices);
        card.Children.Add(Check(L.T("ReplayGain (égalise le volume entre les albums, modifie le son)"), vm.ReplayGain, on => vm.ReplayGain = on, top: 10));
    }

    void Appearance(MainViewModel vm)
    {
        var card = Card("", L.T("Apparence"));

        // Chaque langue est écrite dans sa propre langue : on la retrouve même sans comprendre l'autre.
        card.Children.Add(Label("Langue / Language"));
        var language = new ComboBox { ItemsSource = new[] { "Français", "English" }, SelectedIndex = vm.Language == "en" ? 1 : 0 };
        var restart = new Button
        {
            Content = L.T("Redémarrer pour changer de langue"), Margin = new Thickness(0, 6, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed,
        };
        language.SelectionChanged += (_, _) =>
        {
            vm.Language = language.SelectedIndex == 1 ? "en" : "fr";
            restart.Visibility = (vm.Language == "en") != L.English ? Visibility.Visible : Visibility.Collapsed;
        };
        restart.Click += (_, _) =>
        {
            App.RestartRequested = true;
            Application.Current.Shutdown();
        };
        card.Children.Add(language);
        card.Children.Add(restart);

        card.Children.Add(Label(L.T("Transparence"), 14));
        card.Children.Add(Hint(L.T("Baisse un curseur pour voir à travers la fenêtre. Chaque fenêtre a son propre réglage.")));
        card.Children.Add(SliderRow(L.T("Application"), 0.3, 1, vm.Opacity, v => vm.Opacity = v, Percent));
        card.Children.Add(SliderRow(L.T("Mini-lecteur"), 0.3, 1, vm.MiniOpacity, v => vm.MiniOpacity = v, Percent));
        card.Children.Add(SliderRow(L.T("Paroles (plein écran)"), 0.3, 1, vm.LyricsOpacity, v => vm.LyricsOpacity = v, Percent));

        card.Children.Add(Label(L.T("Image de fond"), 14));
        var images = new StackPanel { Orientation = Orientation.Horizontal };
        var choose = new Button { Content = L.T("Choisir une image…"), Margin = new Thickness(0, 0, 8, 0) };
        choose.Click += (_, _) =>
        {
            var dialog = new OpenFileDialog { Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp" };
            if (dialog.ShowDialog(this) == true) vm.Background = dialog.FileName;
        };
        var remove = new Button { Content = L.T("Image par défaut") };
        remove.Click += (_, _) => vm.Background = null;
        images.Children.Add(choose);
        images.Children.Add(remove);
        card.Children.Add(images);
        card.Children.Add(SliderRow(L.T("Assombrissement"), 0.3, 0.9, vm.Dim, v => vm.Dim = v, Percent));
    }

    void Online(MainViewModel vm)
    {
        var card = Card("", L.T("Discord et mises à jour"));
        card.Children.Add(Check(L.T("Afficher le titre écouté sur Discord"), vm.DiscordEnabled, on => vm.DiscordEnabled = on, top: 0));
        card.Children.Add(Check(L.T("Montrer la pochette du titre sur Discord"), vm.DiscordCovers, on => vm.DiscordCovers = on,
            L.T("Cherche la pochette sur Deezer : seuls l'artiste et le titre sont envoyés.")));
        card.Children.Add(Check(L.T("Chercher une mise à jour au démarrage"), vm.AutoUpdate, on => vm.AutoUpdate = on,
            L.T("Une requête anonyme vers GitHub, rien d'autre n'est envoyé."), top: 12));

        var update = new Button { Content = L.T("Chercher une mise à jour"), Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        var status = new TextBlock { Opacity = 0.7, Margin = new Thickness(0, 6, 0, 0) };
        update.Click += async (_, _) =>
        {
            update.IsEnabled = false;
            status.Text = L.T("Recherche…");
            status.Text = await UpdateFlow.RunAsync(this, vm);
            update.IsEnabled = true;
        };
        card.Children.Add(update);
        card.Children.Add(status);
    }

    void Library(MainViewModel vm)
    {
        var card = Card("", L.T("Dossiers de musique"));
        var folders = new StackPanel();
        card.Children.Add(folders);
        void Fill()
        {
            folders.Children.Clear();
            foreach (var folder in vm.Folders)
            {
                var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
                var drop = new Button { Content = L.T("Retirer"), ToolTip = L.T("Les fichiers restent sur le disque.") };
                drop.Click += (_, _) => { vm.RemoveFolder(folder); Fill(); };
                DockPanel.SetDock(drop, Dock.Right);
                row.Children.Add(drop);
                row.Children.Add(new TextBlock
                {
                    Text = folder, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 0, 10, 0), ToolTip = folder,
                });
                folders.Children.Add(row);
            }
            if (vm.Folders.Count == 0) folders.Children.Add(new TextBlock { Text = L.T("Aucun dossier."), Opacity = 0.6 });
        }
        Fill();
    }
}
