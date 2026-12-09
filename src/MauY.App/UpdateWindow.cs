using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MauY.App;

/// <summary>Le panneau « mise à jour disponible », aux couleurs de MauY-song. Gère aussi le téléchargement.</summary>
sealed class UpdateWindow : Window
{
    static readonly Color Teal = Color.FromRgb(0x4C, 0xD7, 0xC8);
    static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    readonly Func<Task<string?>> install;
    readonly Button yes, no;
    readonly ProgressBar progress;
    readonly TextBlock body, status;

    public bool Installed { get; private set; }

    /// <param name="install">Télécharge et prépare l'installation ; renvoie le texte de l'erreur, ou null si tout va bien.</param>
    public UpdateWindow(Window? owner, long megabytes, Func<Task<string?>> install)
    {
        this.install = install;
        Title = L.T("Mise à jour");
        Width = 460;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStyle = WindowStyle.None;
        ShowInTaskbar = false;
        Foreground = Brushes.White;
        Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x1A, 0x1F));
        if (owner is { IsVisible: true }) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var icon = new Border
        {
            Width = 52, Height = 52, CornerRadius = new CornerRadius(26), VerticalAlignment = VerticalAlignment.Top,
            Background = new SolidColorBrush(Color.FromArgb(0x33, Teal.R, Teal.G, Teal.B)),
            Child = new TextBlock
            {
                Text = "", FontFamily = Icons, FontSize = 24, Foreground = new SolidColorBrush(Teal),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };

        var title = new TextBlock { Text = L.T("Mise à jour disponible"), FontSize = 18, FontWeight = FontWeights.SemiBold };
        body = new TextBlock
        {
            Text = L.F("Une nouvelle version de MauY-song est prête ({0} Mo). L'application redémarre toute seule ; ta musique et tes réglages sont conservés.", megabytes),
            TextWrapping = TextWrapping.Wrap, Opacity = 0.8, Margin = new Thickness(0, 6, 0, 0),
        };
        progress = new ProgressBar { Height = 4, IsIndeterminate = true, Margin = new Thickness(0, 14, 0, 0), Visibility = Visibility.Collapsed, BorderThickness = new Thickness(0), MinHeight = 0 };
        status = new TextBlock { Opacity = 0.7, FontSize = 12, Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };

        yes = new Button
        {
            Content = L.T("Installer"), MinWidth = 110, IsDefault = true, FontWeight = FontWeights.SemiBold,
            Background = new SolidColorBrush(Teal), Foreground = new SolidColorBrush(Color.FromRgb(0x08, 0x16, 0x1A)),
        };
        no = new Button { Content = L.T("Plus tard"), MinWidth = 100, IsCancel = true, Margin = new Thickness(0, 0, 8, 0) };
        yes.Click += async (_, _) => await InstallAsync();
        no.Click += (_, _) => Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        buttons.Children.Add(no);
        buttons.Children.Add(yes);

        var text = new StackPanel { Margin = new Thickness(16, 0, 0, 0) };
        text.Children.Add(title);
        text.Children.Add(body);
        text.Children.Add(progress);
        text.Children.Add(status);
        var top = new DockPanel();
        DockPanel.SetDock(icon, Dock.Left);
        top.Children.Add(icon);
        top.Children.Add(text);
        var column = new StackPanel { Margin = new Thickness(22) };
        column.Children.Add(top);
        column.Children.Add(buttons);

        Content = new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(0x2C, 0x55, 0x5C)), BorderThickness = new Thickness(1), Child = column };
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is not Button) DragMove(); };
        Closing += (_, e) => { if (busy) e.Cancel = true; };   // pas de fermeture en plein téléchargement
    }

    bool busy;

    internal async Task InstallAsync()
    {
        if (busy) return;
        busy = true;
        yes.IsEnabled = no.IsEnabled = false;
        progress.Visibility = status.Visibility = Visibility.Visible;
        status.Text = L.T("Téléchargement de la mise à jour…");
        var error = await install();
        busy = false;
        if (error is null)
        {
            Installed = true;
            status.Text = L.T("Installation en cours…");
            Close();
            return;
        }
        progress.Visibility = Visibility.Collapsed;
        status.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xB4, 0xA0));
        status.Text = L.F("Mise à jour impossible : {0}", error);
        yes.Visibility = Visibility.Collapsed;
        no.Content = L.T("Fermer");
        no.IsEnabled = true;
    }
}
