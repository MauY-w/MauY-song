using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using MauY.Core;

namespace MauY.App;

/// <summary>Petite fenêtre toujours au premier plan ; la fermer ramène la grande.</summary>
sealed class MiniPlayerWindow : Window
{
    static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public MiniPlayerWindow(MainViewModel vm)
    {
        Title = "MauY-song";
        Transparency.Follow(this, vm, () => vm.MiniOpacity, nameof(MainViewModel.MiniOpacity));
        Width = 480;
        SizeToContent = SizeToContent.Height;   // la liste de recherche l'agrandit
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        Foreground = Brushes.White;
        Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x1A, 0x1F));
        Left = SystemParameters.WorkArea.Right - Width - 16;
        Top = SystemParameters.WorkArea.Bottom - 150 - 16;

        var root = new DockPanel();
        Content = new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(0x2C, 0x55, 0x5C)), BorderThickness = new Thickness(1), Child = root };

        // ----- bas : temps écoulé, barre cliquable, durée -----
        var elapsed = new TextBlock { Text = "0:00", FontSize = 12, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center, MinWidth = 34 };
        var total = new TextBlock { Text = "0:00", FontSize = 12, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center, MinWidth = 34, TextAlignment = TextAlignment.Right };
        var seek = new Slider { Minimum = 0, Maximum = 1, IsMoveToPointEnabled = true, Focusable = false, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        var time = new DockPanel { Margin = new Thickness(10, 0, 10, 8) };
        DockPanel.SetDock(elapsed, Dock.Left);
        DockPanel.SetDock(total, Dock.Right);
        time.Children.Add(elapsed);
        time.Children.Add(total);
        time.Children.Add(seek);
        DockPanel.SetDock(time, Dock.Bottom);
        root.Children.Add(time);

        // ----- recherche (cachée tant qu'on ne clique pas sur la loupe) -----
        var searchBox = new TextBox { Margin = new Thickness(10, 0, 10, 4), ToolTip = L.T("Rechercher un titre, un artiste, un album…") };
        var results = new ListBox { MaxHeight = 170, Margin = new Thickness(10, 0, 10, 6), Focusable = false };
        var search = new StackPanel { Visibility = Visibility.Collapsed };
        search.Children.Add(searchBox);
        search.Children.Add(results);
        DockPanel.SetDock(search, Dock.Bottom);
        root.Children.Add(search);
        IReadOnlyList<Track> found = [];

        void Fill()
        {
            found = searchBox.Text.Trim().Length == 0 ? [] : vm.Find(searchBox.Text, 30);
            results.ItemsSource = found.Select(t => $"{t.Title} — {L.T(t.Artist)}").ToList();
            results.Visibility = found.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (found.Count > 0) results.SelectedIndex = 0;
        }
        void PlayChosen()
        {
            if (results.SelectedIndex < 0 || results.SelectedIndex >= found.Count) return;
            vm.PlayList(found, found[results.SelectedIndex]);
        }
        searchBox.TextChanged += (_, _) => Fill();
        searchBox.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Down && results.SelectedIndex < found.Count - 1) results.SelectedIndex++;
            else if (e.Key == Key.Up && results.SelectedIndex > 0) results.SelectedIndex--;
            else if (e.Key == Key.Enter) PlayChosen();
            else if (e.Key == Key.Escape) { ToggleSearch(false); }
            else return;
            e.Handled = true;
        };
        results.MouseDoubleClick += (_, _) => PlayChosen();

        void ToggleSearch(bool open)
        {
            search.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            if (open) searchBox.Focus();
            else { searchBox.Clear(); Focus(); }
            // La fenêtre grandit vers le bas : on la remonte si elle sortirait de l'écran.
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
                Top = Math.Min(Top, SystemParameters.WorkArea.Bottom - ActualHeight - 8));
        }

        // ----- haut : pochette, titre, boutons -----
        var cover = new Image { Width = 84, Height = 84, Margin = new Thickness(8), Stretch = Stretch.UniformToFill, VerticalAlignment = VerticalAlignment.Top };
        CoverImage.SetSize(cover, 200);
        DockPanel.SetDock(cover, Dock.Left);

        Button IconButton(string glyph, string tip, Action click)
        {
            var button = new Button
            {
                Content = glyph, ToolTip = tip, Style = (Style)Application.Current.FindResource("Icon"),
                Focusable = false, Width = 40, Margin = new Thickness(0),
            };
            button.Click += (_, _) => click();
            return button;
        }

        var restore = IconButton("\uE740", L.T("Revenir à la grande fenêtre (Échap)"), Close);
        restore.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(restore, Dock.Right);

        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 0, 4) };
        var title = new TextBlock { FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        var artist = new TextBlock { Opacity = 0.75, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
        var play = IconButton("\uE768", L.T("Lecture / pause (Espace)"), vm.TogglePause);
        var loupe = IconButton("\uE721", L.T("Rechercher un titre"), () => ToggleSearch(search.Visibility != Visibility.Visible));

        var volume = new Slider { Minimum = 0, Maximum = 100, Width = 90, Value = vm.Volume, IsMoveToPointEnabled = true, Focusable = false, VerticalAlignment = VerticalAlignment.Center };
        var speaker = new TextBlock { Text = "\uE767", FontFamily = Icons, FontSize = 16, Opacity = 0.85, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
        var level = new TextBlock { FontSize = 11, Opacity = 0.7, Width = 30, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
        var syncing = false;
        void ShowVolume()
        {
            syncing = true;
            volume.Value = vm.Volume;
            syncing = false;
            level.Text = $"{Math.Round(vm.Volume)} %";
            speaker.Text = vm.Volume <= 0 ? "\uE74F" : "\uE767";
        }
        volume.ValueChanged += (_, e) => { if (!syncing) vm.Volume = Math.Round(e.NewValue); level.Text = $"{Math.Round(e.NewValue)} %"; };
        volume.ToolTip = L.T("Volume");
        MouseWheel += (_, e) => { vm.Volume = Math.Clamp(vm.Volume + (e.Delta > 0 ? 5 : -5), 0, 100); e.Handled = true; };

        var buttons = new DockPanel();
        var left = new StackPanel { Orientation = Orientation.Horizontal };
        left.Children.Add(IconButton("\uE892", L.T("Précédent"), vm.Previous));
        left.Children.Add(play);
        left.Children.Add(IconButton("\uE893", L.T("Suivant"), vm.Next));
        left.Children.Add(loupe);
        var right = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 10, 0) };
        right.Children.Add(speaker);
        right.Children.Add(volume);
        right.Children.Add(level);
        DockPanel.SetDock(right, Dock.Right);
        buttons.Children.Add(right);
        buttons.Children.Add(left);

        panel.Children.Add(title);
        panel.Children.Add(artist);
        panel.Children.Add(buttons);

        root.Children.Add(cover);
        root.Children.Add(restore);
        root.Children.Add(panel);

        void Show()
        {
            title.Text = vm.Playing?.Title ?? L.T("Rien en cours");
            artist.Text = vm.Playing is null ? "" : L.T(vm.Playing.Artist);
            CoverImage.SetPath(cover, vm.Playing?.Path);
        }
        PropertyChangedEventHandler changed = (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.Playing)) Show();
            else if (e.PropertyName == nameof(MainViewModel.Volume)) ShowVolume();
        };
        vm.PropertyChanged += changed;
        Show();
        ShowVolume();

        var seeking = false;
        seek.PreviewMouseLeftButtonDown += (_, _) => seeking = true;
        seek.PreviewMouseLeftButtonUp += (_, _) =>
        {
            if (vm.Playing is not null) vm.Seek(seek.Value * vm.Duration);
            seeking = false;
        };

        var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        clock.Tick += (_, _) =>
        {
            var duration = vm.Playing is null ? 0 : vm.Duration;
            if (!seeking) seek.Value = duration > 0 ? Math.Clamp(vm.Position / duration, 0, 1) : 0;
            elapsed.Text = MainViewModel.Time(seeking ? seek.Value * duration : vm.Playing is null ? 0 : vm.Position);
            total.Text = MainViewModel.Time(duration);
            play.Content = vm.Playing is not null && !vm.IsPaused ? "\uE769" : "\uE768";
        };
        clock.Start();
        Closed += (_, _) => { vm.PropertyChanged -= changed; clock.Stop(); };

        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is not (Slider or System.Windows.Controls.Primitives.Thumb)) DragMove(); };
        PreviewKeyDown += (_, e) =>
        {
            if (searchBox.IsKeyboardFocused) return;   // en tapant, Espace et Échap restent au champ de recherche
            if (e.Key == Key.Escape) Close();
            else if (e.Key == Key.Space) vm.TogglePause();
            else return;
            e.Handled = true;
        };
    }
}
