using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MauY.Core;
using Microsoft.Win32;

namespace MauY.App;

public partial class MainWindow : Window
{
    const string RowFormat = "mauy-row";

    readonly MainViewModel vm;
    readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromMilliseconds(200) };
    readonly DispatcherTimer typing = new() { Interval = TimeSpan.FromMilliseconds(150) };
    readonly DispatcherTimer motion = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    bool seeking, syncing;
    string? shownReason;
    Point dragStart;
    TrackRow? dragged;

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        L.Apply(this);
        this.vm = vm;
        Transparency.Follow(this, vm, () => vm.Opacity, nameof(MainViewModel.Opacity));

        OrderBox.ItemsSource = new[]
        {
            L.T("Normal"), L.T("Répéter la liste"), L.T("Répéter le titre"), L.T("Aléatoire (pistes)"), L.T("Aléatoire (albums)"),
        };

        vm.PropertyChanged += (_, e) => Update(e.PropertyName);
        WireButtons();
        WireList();
        WireFilters();
        EqualizerButton.Click += (_, _) => new EqualizerWindow(this, vm).ShowDialog();

        clock.Tick += (_, _) => Tick();
        clock.Start();
        motion.Tick += (_, _) => MoveSeekBar();
        motion.Start();
        SmoothScroll.Attach(TrackList);
        DeviceBox.DropDownOpened += (_, _) => ShowDevices();   // une carte a pu être branchée
        typing.Tick += (_, _) => { typing.Stop(); vm.Query = SearchBox.Text; };
        SearchBox.TextChanged += (_, _) =>
        {
            SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            typing.Stop();
            typing.Start();
        };

        PreviewKeyDown += OnKey;
        DragOver += (_, e) =>
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        };
        Drop += async (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) await Add(paths);
        };
        SourceInitialized += (_, _) => MediaKeys.Register(this, vm);

        foreach (var name in new[] { "Tabs", "Rows", "Playing", "Order", "Volume", "Exclusive", "Background", "Dim", "Message", "Device", "Genres", "Artists", "Albums" })
            Update(name);
    }

    void WireButtons()
    {
        PlayButton.Click += (_, _) => vm.TogglePause();
        StopButton.Click += (_, _) => vm.Stop();
        NextButton.Click += (_, _) => vm.Next();
        PreviousButton.Click += (_, _) => vm.Previous();
        StopAfterItem.Click += (_, _) => vm.StopAfterCurrent = StopAfterItem.IsChecked;
        OrderBox.SelectionChanged += (_, _) => { if (!syncing) vm.Order = (PlayOrder)OrderBox.SelectedIndex; };
        VolumeSlider.ValueChanged += (_, e) => { if (!syncing) vm.Volume = Math.Round(e.NewValue); };
        DeviceBox.SelectionChanged += (_, _) => { if (!syncing && DeviceBox.SelectedValue is string id) vm.Device = id; };
        ExclusiveRadio.Click += (_, _) => vm.Exclusive = true;
        SharedRadio.Click += (_, _) => vm.Exclusive = false;
        SettingsButton.Click += (_, _) => new SettingsWindow(vm) { Owner = this }.ShowDialog();
        FullButton.Click += (_, _) => ShowFull();
        MiniButton.Click += (_, _) => ShowMini();
        GitHubButton.Click += (_, _) => UpdateFlow.OpenProject();
        AddFolderButton.Click += async (_, _) => await PickFolder();
        WelcomeButton.Click += async (_, _) => await PickFolder();

        Seek.PreviewMouseLeftButtonDown += (_, _) => seeking = true;
        Seek.PreviewMouseLeftButtonUp += (_, _) =>
        {
            vm.Seek(Seek.Value * vm.Duration);
            seeking = false;
        };
    }

    void ShowFull() => new NowPlayingWindow(this, vm).ShowDialog();

    internal MiniPlayerWindow ShowMini()
    {
        var mini = new MiniPlayerWindow(vm);
        mini.Closed += (_, _) => { Show(); Activate(); };
        mini.Show();
        Hide();   // les touches multimédia restent actives
        return mini;
    }

    async Task PickFolder()
    {
        var dialog = new OpenFolderDialog { Title = L.T("Dossier de musique"), Multiselect = true };
        if (dialog.ShowDialog(this) == true) await Add(dialog.FolderNames);
    }

    async Task Add(string[] paths)
    {
        // La première analyse peut être longue : l'écran d'accueil doit le dire aussi.
        vm.Message = L.T("Analyse en cours…");
        WelcomeButton.Content = L.T("Analyse en cours…");
        WelcomeButton.IsEnabled = AddFolderButton.IsEnabled = false;
        try
        {
            await vm.AddPathsAsync(paths);
            vm.Message = "";
        }
        finally
        {
            WelcomeButton.Content = L.T("Ajouter ma musique");
            WelcomeButton.IsEnabled = AddFolderButton.IsEnabled = true;
        }
    }

    // ---------- Affichage ----------

    void Update(string? property)
    {
        var was = syncing;
        syncing = true;
        switch (property)
        {
            case "Rows":
                // Une note ou un tag modifié ne doit pas renvoyer en haut de la liste.
                var scroll = shownList == (vm.CurrentPlaylist, vm.Rows.Count) ? Descendant<ScrollViewer>(TrackList) : null;
                var offset = scroll?.VerticalOffset ?? 0;
                shownList = (vm.CurrentPlaylist, vm.Rows.Count);
                var view = new ListCollectionView(vm.Rows.ToList());
                if (vm.CurrentPlaylist is null) view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(TrackRow.Group)));
                TrackList.ItemsSource = view;
                if (offset > 0) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => scroll!.ScrollToVerticalOffset(offset));
                // La bibliothèque n'est interrogée que lorsque la liste est vide.
                Welcome.Visibility = vm.Rows.Count == 0 && vm.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
                break;
            case "Tabs" or "CurrentPlaylist":
                BuildTabs();
                break;
            case "Playing":
                ShowPlaying();
                break;
            case "Order":
                OrderBox.SelectedIndex = (int)vm.Order;
                break;
            case "StopAfterCurrent":
                StopAfterItem.IsChecked = vm.StopAfterCurrent;
                StopButton.Foreground = vm.StopAfterCurrent ? Brushes.OrangeRed : Foreground;
                break;
            case "Volume":
                VolumeSlider.Value = vm.Volume;
                VolumeText.Text = $"{vm.Volume:0} %";
                break;
            case "Exclusive":
                ExclusiveRadio.IsChecked = vm.Exclusive;
                SharedRadio.IsChecked = !vm.Exclusive;
                break;
            case "Genres":
                Fill(GenreBox, L.T("Tous les genres"), vm.Genres, vm.FilterGenre);
                break;
            case "Artists":
                Fill(ArtistBox, L.T("Tous les artistes"), vm.Artists, vm.FilterArtist);
                break;
            case "Albums":
                Fill(AlbumBox, L.T("Tous les albums"), vm.Albums, vm.FilterAlbum);
                break;
            case "Device":
                ShowDevices();
                break;
            case "Background":
                ShowBackground();
                break;
            case "Dim":
                Veil.Opacity = vm.Dim;
                break;
            case "Message":
                MessageText.Text = L.T(vm.Message);
                break;
        }
        syncing = was;
    }

    void ShowDevices()
    {
        var was = syncing;
        syncing = true;
        DeviceBox.ItemsSource = vm.Devices.Select(d => d with { Name = L.T(d.Name) }).ToList();
        DeviceBox.SelectedValue = vm.Device;
        syncing = was;
    }

    // 30 fois par seconde : seulement la barre, pour qu'elle avance sans à-coups.
    void MoveSeekBar()
    {
        if (WindowState == WindowState.Minimized) return;
        var duration = vm.Playing is null ? 0 : vm.Duration;
        var position = duration > 0 ? vm.Position : 0;
        if (!seeking) Seek.Value = duration > 0 ? position / duration : 0;
        var elapsed = MainViewModel.Time(seeking ? Seek.Value * duration : position);
        if (ElapsedText.Text != elapsed) ElapsedText.Text = elapsed;
    }

    void Tick()
    {
        var playing = vm.Playing is not null;
        LengthText.Text = MainViewModel.Time(playing ? vm.Duration : 0);
        StatusText.Text = vm.Status();
        PlayButton.Content = playing && !vm.IsPaused ? "\uE769" : "\uE768";

        var reason = vm.IntactReason;
        if (reason != shownReason)   // ne rien redessiner tant que rien ne change
        {
            shownReason = reason;
            var intact = reason.Length == 0;
            IntactText.Text = intact ? L.T("● Son intact") : "○ " + L.T(reason);
            IntactBadge.Background = new SolidColorBrush(intact ? Color.FromRgb(0x1B, 0x7F, 0x5A)
                : vm.IsVirtualOutput ? Color.FromArgb(0x90, 0xB3, 0x5A, 0x00) : Color.FromArgb(0x30, 255, 255, 255));
            IntactBadge.ToolTip = intact ? L.T("Le fichier est envoyé à la carte son sans modification.")
                : vm.IsVirtualOutput ? L.T("Pour la meilleure qualité, choisis directement ta carte son dans la liste des sorties, puis « Exclusif ».")
                : L.T("Son intact : mode Exclusif, volume à 100 %, ReplayGain coupé, fréquence acceptée par la carte.");
        }
        if (ExclusiveRadio.IsChecked != vm.Exclusive) Update("Exclusive"); // bascule automatique en partagé
        if (DeviceBox.SelectedValue as string != vm.Device) ShowDevices();
    }

    void ShowPlaying()
    {
        var t = vm.Playing;
        TitleText.Text = t?.Title ?? "";
        ArtistText.Text = t is null ? "" : L.T(t.Artist);
        AlbumText.Text = t is null ? "" : t.Year > 0 ? $"{L.T(t.Album)} ({t.Year})" : L.T(t.Album);
        TechText.Text = t is null ? "" : t.Bitrate > 0 ? $"{t.Bitrate} kbps {t.Codec}" : t.Codec;
        CoverImage.SetPath(BigCover, t?.Path);
        Title = t is null ? "MauY-song" : $"{t.Title} - {L.T(t.Artist)} — MauY-song";
    }

    // Image choisie dans les réglages ; sinon (ou si elle a disparu) celle de l'application.
    void ShowBackground()
    {
        ImageSource? image = null;
        try
        {
            if (vm.Background is { } path && File.Exists(path))
                image = CoverImage.Decode(File.ReadAllBytes(path), 1920);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        Wallpaper.Source = image ?? new BitmapImage(new Uri("pack://application:,,,/MauY-song;component/fondapp.png"));
    }

    // ---------- Filtres ----------

    (long?, int) shownList = (null, -1);

    void WireFilters()
    {
        FilterButton.Click += (_, _) =>
        {
            var show = FilterButton.IsChecked == true;
            FilterRow.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show) vm.ClearFilters();   // jamais de filtre actif et invisible
        };
        // « Tous » est le premier choix ; on diffère : la liste se reconstruit pendant l'événement.
        void Wire(ComboBox box, Action<string?> set) => box.SelectionChanged += (_, _) =>
        {
            if (syncing || box.SelectedIndex < 0) return;
            var value = box.SelectedIndex == 0 ? null : (string)box.SelectedItem;
            Dispatcher.BeginInvoke(() => set(value));
        };
        Wire(GenreBox, v => vm.FilterGenre = v);
        Wire(ArtistBox, v => vm.FilterArtist = v);
        Wire(AlbumBox, v => vm.FilterAlbum = v);
    }

    static void Fill(ComboBox box, string all, IReadOnlyList<string> values, string? selected)
    {
        box.ItemsSource = new[] { all }.Concat(values).ToList();
        box.SelectedIndex = selected is null ? 0 : values.ToList().IndexOf(selected) + 1;
    }

    static T? Descendant<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) return match;
            if (Descendant<T>(child) is { } deeper) return deeper;
        }
        return null;
    }

    // ---------- Onglets ----------

    void BuildTabs()
    {
        TabStrip.Children.Clear();
        foreach (var tab in vm.Tabs)
        {
            var button = new ToggleButton
            {
                Content = tab.Automatic ? "⟳ " + tab.Name : tab.Name, IsChecked = tab.Id == vm.CurrentPlaylist, Focusable = false, Margin = new Thickness(0, 0, 4, 0),
            };
            button.Click += (_, _) => vm.ShowPlaylist(tab.Id);
            if (tab.Id is { } id)
            {
                var menu = new ContextMenu();
                menu.Items.Add(Item(L.T("Renommer…"), () =>
                {
                    if (NameDialog.Ask(this, L.T("Renommer la playlist"), tab.Name) is { } name) vm.RenamePlaylist(id, name);
                }));
                menu.Items.Add(Item(L.T("Supprimer"), () =>
                {
                    if (MessageBox.Show(this, L.F("Supprimer la playlist « {0} » ? Les fichiers restent sur le disque.", tab.Name),
                            "MauY-song", MessageBoxButton.YesNo) == MessageBoxResult.Yes) vm.DeletePlaylist(id);
                }));
                button.ContextMenu = menu;
            }
            TabStrip.Children.Add(button);
        }
        var add = new Button { Content = "+", ToolTip = L.T("Nouvelle playlist ou liste automatique"), Focusable = false };
        var choices = new ContextMenu();
        add.Click += (_, _) =>
        {
            choices.Items.Clear();
            void Auto(string name, string search) => vm.ShowPlaylist(vm.CreatePlaylist(name, search));
            choices.Items.Add(Item(L.T("Nouvelle playlist…"), () =>
            {
                if (NameDialog.Ask(this, L.T("Nouvelle playlist"), "") is { } name) vm.ShowPlaylist(vm.CreatePlaylist(name));
            }));
            var fromSearch = Item(L.T("Liste automatique avec la recherche actuelle…"), () =>
            {
                var search = SearchBox.Text.Trim();
                if (NameDialog.Ask(this, L.T("Liste automatique"), search) is not { } name) return;
                SearchBox.Clear();
                vm.Query = "";
                Auto(name, search);
            });
            fromSearch.IsEnabled = SearchBox.Text.Trim().Length > 0;
            choices.Items.Add(fromSearch);
            choices.Items.Add(Item(L.T("Importer une liste (Spotify, CSV, texte, M3U)…"), Import));
            choices.Items.Add(new Separator());
            choices.Items.Add(Item(L.T("✨ Mon mix (40 titres selon tes goûts)"), () => { SearchBox.Clear(); vm.MakeMix(); }));
            choices.Items.Add(Item(L.T("★ Mes favoris (4 étoiles et plus)"), () => Auto(L.T("Favoris"), "note:>=4")));
            choices.Items.Add(Item(L.T("Jamais écoutés"), () => Auto(L.T("Jamais écoutés"), "ecoutes:0")));
            choices.PlacementTarget = add;
            choices.IsOpen = true;
        };
        TabStrip.Children.Add(add);
    }

    void Import()
    {
        var dialog = new OpenFileDialog
        {
            Title = L.T("Liste de titres à importer"),
            Filter = L.T("Listes de titres") + "|*.json;*.csv;*.txt;*.m3u;*.m3u8|" + L.T("Tous les fichiers") + "|*.*",
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            SearchBox.Clear();
            new ImportReportWindow(this, vm.ImportPlaylists(dialog.FileName)).ShowDialog();
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, L.T(e.Message), L.T("Import impossible"));
        }
    }

    static MenuItem Item(string header, Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => action();
        return item;
    }

    // ---------- Liste ----------

    IEnumerable<TrackRow> Selected => TrackList.SelectedItems.Cast<TrackRow>().OrderBy(r => TrackList.Items.IndexOf(r));

    static TrackRow? RowAt(object source)
    {
        for (var d = source as DependencyObject; d is not null; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is ListViewItem { DataContext: TrackRow row }) return row;
        return null;
    }

    void WireList()
    {
        TrackList.MouseDoubleClick += (_, e) =>
        {
            if (e.ChangedButton == MouseButton.Left && RowAt(e.OriginalSource) is { } row) vm.Play(row.Track);
        };
        TrackList.ContextMenu = new ContextMenu();
        TrackList.ContextMenuOpening += (_, e) =>
        {
            if (RowAt(e.OriginalSource) is null) { e.Handled = true; return; }
            FillMenu(TrackList.ContextMenu);
        };

        // Réordonner une playlist à la souris.
        TrackList.AllowDrop = true;
        TrackList.PreviewMouseLeftButtonDown += (_, e) => { dragStart = e.GetPosition(null); dragged = RowAt(e.OriginalSource); };
        TrackList.PreviewMouseMove += (_, e) =>
        {
            if (vm.CurrentPlaylist is null || dragged is null || e.LeftButton != MouseButtonState.Pressed) return;
            if (Math.Abs(e.GetPosition(null).Y - dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            var row = dragged;
            dragged = null;
            DragDrop.DoDragDrop(TrackList, new DataObject(RowFormat, row), DragDropEffects.Move);
        };
        TrackList.Drop += (_, e) =>
        {
            if (e.Data.GetData(RowFormat) is not TrackRow from || RowAt(e.OriginalSource) is not { } to) return;
            vm.MoveInPlaylist(TrackList.Items.IndexOf(from), TrackList.Items.IndexOf(to));
            e.Handled = true;
        };
    }

    void FillMenu(ContextMenu menu)
    {
        var rows = Selected.ToList();
        menu.Items.Clear();
        if (rows.Count == 0) return;
        menu.Items.Add(Item(L.T("Lire"), () => vm.Play(rows[0].Track)));
        menu.Items.Add(Item(L.T("Lire ensuite"), () => { foreach (var r in rows.AsEnumerable().Reverse()) vm.PlayNext(r.Track); }));
        menu.Items.Add(Item(L.T("Ajouter à la file d'attente"), () => { foreach (var r in rows) vm.Enqueue(r.Track); }));

        var add = new MenuItem { Header = L.T("Ajouter à la playlist") };
        foreach (var tab in vm.Tabs.Where(t => t.Id is not null && !t.Automatic))
            add.Items.Add(Item(tab.Name, () => { foreach (var r in rows) vm.AddToPlaylist(tab.Id!.Value, r.Track); }));
        add.Items.Add(Item(L.T("Nouvelle playlist…"), () =>
        {
            if (NameDialog.Ask(this, L.T("Nouvelle playlist"), "") is not { } name) return;
            var id = vm.CreatePlaylist(name);
            foreach (var r in rows) vm.AddToPlaylist(id, r.Track);
        }));
        menu.Items.Add(add);

        if (vm.CurrentPlaylist is not null && !vm.IsAutomatic) menu.Items.Add(Item(L.T("Retirer de la playlist"), RemoveSelected));

        var rating = new MenuItem { Header = L.T("Note") };
        for (int n = 5; n >= 0; n--)
        {
            var stars = n;
            rating.Items.Add(Item(n == 0 ? L.T("Sans note") : new string('★', n),
                () => { foreach (var r in rows) vm.Rate(r.Track, stars); }));
        }
        menu.Items.Add(rating);
        menu.Items.Add(new Separator());
        var tracks = rows.Select(r => r.Track).ToList();
        menu.Items.Add(Item(L.T("Propriétés / modifier les tags…"), () => new PropertiesWindow(this, vm, tracks).ShowDialog()));
        menu.Items.Add(Item(L.T("Convertir…"), () => new ConvertWindow(this, tracks).ShowDialog()));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(L.T("Ouvrir l'emplacement du fichier"), () =>
            Process.Start("explorer.exe", $"/select,\"{rows[0].Track.Path}\"")));
    }

    void RemoveSelected()
    {
        // De bas en haut pour que les positions restantes restent justes.
        foreach (var index in Selected.Select(r => TrackList.Items.IndexOf(r)).OrderDescending().ToList())
            vm.RemoveFromPlaylist(index);
    }

    void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11) { ShowFull(); e.Handled = true; return; }
        if (e.Key == Key.M && Keyboard.Modifiers == ModifierKeys.Control) { ShowMini(); e.Handled = true; return; }
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
            return;
        }
        if (Keyboard.FocusedElement is TextBox box)
        {
            if (box == SearchBox && e.Key == Key.Escape) { SearchBox.Clear(); TrackList.Focus(); }
            if (box == SearchBox && e.Key == Key.Enter)
            {
                typing.Stop();
                vm.Query = SearchBox.Text;
                if (vm.Rows.Count > 0) vm.Play(vm.Rows[0].Track);
            }
            return;
        }
        switch (e.Key)
        {
            case Key.Space: vm.TogglePause(); break;
            case Key.Left: vm.Seek(vm.Position - 5); break;
            case Key.Right: vm.Seek(vm.Position + 5); break;
            case Key.Enter when TrackList.SelectedItem is TrackRow row: vm.Play(row.Track); break;
            case Key.Delete when vm.CurrentPlaylist is not null: RemoveSelected(); break;
            default: return;
        }
        e.Handled = true;
    }
}
