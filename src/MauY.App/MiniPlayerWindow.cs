using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MauY.App;

/// <summary>Petite fenêtre toujours au premier plan ; la fermer ramène la grande.</summary>
sealed class MiniPlayerWindow : Window
{
    public MiniPlayerWindow(MainViewModel vm)
    {
        Title = "MauY-song";
        Transparency.Follow(this, vm);
        Width = 380;
        Height = 104;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        Foreground = Brushes.White;
        Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x1A, 0x1F));
        Left = SystemParameters.WorkArea.Right - Width - 16;
        Top = SystemParameters.WorkArea.Bottom - Height - 16;

        var root = new DockPanel();
        Content = new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(0x2C, 0x55, 0x5C)), BorderThickness = new Thickness(1), Child = root };

        var progress = new ProgressBar { Height = 3, Maximum = 1, BorderThickness = new Thickness(0), MinHeight = 0 };
        DockPanel.SetDock(progress, Dock.Bottom);
        root.Children.Add(progress);

        var cover = new Image { Width = 84, Height = 84, Margin = new Thickness(8), Stretch = Stretch.UniformToFill };
        CoverImage.SetSize(cover, 200);
        DockPanel.SetDock(cover, Dock.Left);
        root.Children.Add(cover);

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

        var restore = IconButton("", L.T("Revenir à la grande fenêtre (Échap)"), Close);
        restore.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(restore, Dock.Right);
        root.Children.Add(restore);

        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var title = new TextBlock { FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        var artist = new TextBlock { Opacity = 0.75, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        var play = IconButton("", L.T("Lecture / pause (Espace)"), vm.TogglePause);
        buttons.Children.Add(IconButton("", L.T("Précédent"), vm.Previous));
        buttons.Children.Add(play);
        buttons.Children.Add(IconButton("", L.T("Suivant"), vm.Next));
        panel.Children.Add(title);
        panel.Children.Add(artist);
        panel.Children.Add(buttons);
        root.Children.Add(panel);

        void Show()
        {
            title.Text = vm.Playing?.Title ?? L.T("Rien en cours");
            artist.Text = vm.Playing is null ? "" : L.T(vm.Playing.Artist);
            CoverImage.SetPath(cover, vm.Playing?.Path);
        }
        PropertyChangedEventHandler changed = (_, e) => { if (e.PropertyName == nameof(MainViewModel.Playing)) Show(); };
        vm.PropertyChanged += changed;
        Show();

        var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        clock.Tick += (_, _) =>
        {
            progress.Value = vm.Playing is not null && vm.Duration > 0 ? vm.Position / vm.Duration : 0;
            play.Content = vm.Playing is not null && !vm.IsPaused ? "" : "";
        };
        clock.Start();
        Closed += (_, _) => { vm.PropertyChanged -= changed; clock.Stop(); };

        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
            else if (e.Key == Key.Space) vm.TogglePause();
            else return;
            e.Handled = true;
        };
    }
}
