using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace MauY.App;

static class NameDialog
{
    public static string? Ask(Window owner, string title, string initial)
    {
        var box = new TextBox { Text = initial, Margin = new Thickness(0, 0, 0, 12) };
        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = L.T("Annuler"), IsCancel = true, MinWidth = 90 };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(box);
        panel.Children.Add(buttons);
        var window = new Window
        {
            Title = title, Owner = owner, Content = panel, Width = 360, SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        ok.Click += (_, _) => window.DialogResult = true;
        window.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        return window.ShowDialog() == true && box.Text.Trim().Length > 0 ? box.Text.Trim() : null;
    }
}

sealed class SettingsWindow : Window
{
    public SettingsWindow(MainViewModel vm)
    {
        Title = L.T("Réglages");
        Width = 520;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(18) };
        Content = panel;

        void Heading(string text) => panel.Children.Add(new TextBlock
        {
            Text = text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 6),
        });

        Heading(L.T("Sortie audio"));
        var devices = new ComboBox
        {
            ItemsSource = vm.Devices.Select(x => x with { Name = L.T(x.Name) }).ToList(), DisplayMemberPath = "Name", SelectedValuePath = "Id",
            SelectedValue = vm.Device, HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        devices.SelectionChanged += (_, _) => { if (devices.SelectedValue is string id) vm.Device = id; };
        panel.Children.Add(devices);

        var gain = new CheckBox
        {
            Content = L.T("ReplayGain (égalise le volume entre les albums, modifie le son)"), IsChecked = vm.ReplayGain,
            Margin = new Thickness(0, 8, 0, 0),
        };
        gain.Click += (_, _) => vm.ReplayGain = gain.IsChecked == true;
        panel.Children.Add(gain);

        // Chaque langue est écrite dans sa propre langue : on la retrouve même sans comprendre l'autre.
        Heading("Langue / Language");
        var language = new ComboBox { ItemsSource = new[] { "Français", "English" }, SelectedIndex = vm.Language == "en" ? 1 : 0 };
        var restart = new Button
        {
            Content = L.T("Redémarrer pour changer de langue"), Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed,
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
        panel.Children.Add(language);
        panel.Children.Add(restart);

        Heading(L.T("Apparence"));
        panel.Children.Add(new TextBlock { Text = L.T("Opacité de l'application (baisser pour voir à travers)") });
        var opacity = new Slider { Minimum = 0.3, Maximum = 1, Value = vm.Opacity };
        opacity.ValueChanged += (_, e) => vm.Opacity = e.NewValue;
        panel.Children.Add(opacity);

        Heading(L.T("Image de fond"));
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
        panel.Children.Add(images);

        panel.Children.Add(new TextBlock { Text = L.T("Assombrissement (lisibilité du texte)"), Margin = new Thickness(0, 8, 0, 0) });
        var dim = new Slider { Minimum = 0.3, Maximum = 0.9, Value = vm.Dim };
        dim.ValueChanged += (_, e) => vm.Dim = e.NewValue;
        panel.Children.Add(dim);

        Heading(L.T("Dossiers de musique"));
        var folders = new StackPanel();
        panel.Children.Add(folders);
        void Fill()
        {
            folders.Children.Clear();
            foreach (var folder in vm.Folders)
            {
                var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                var drop = new Button { Content = L.T("Retirer"), ToolTip = L.T("Les fichiers restent sur le disque.") };
                drop.Click += (_, _) => { vm.RemoveFolder(folder); Fill(); };
                DockPanel.SetDock(drop, Dock.Right);
                row.Children.Add(drop);
                row.Children.Add(new TextBlock { Text = folder, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                folders.Children.Add(row);
            }
            if (vm.Folders.Count == 0) folders.Children.Add(new TextBlock { Text = L.T("Aucun dossier."), Opacity = 0.6 });
        }
        Fill();

        Closed += (_, _) => vm.SaveState();   // enregistre aussi l'assombrissement
    }
}
