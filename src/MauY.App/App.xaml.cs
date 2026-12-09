using System.Windows;
using MauY.Audio;
using MauY.Core;

namespace MauY.App;

public partial class App : Application
{
    MpvEngine? engine;
    Library? library;
    FolderWatcher? watcher;
    MainViewModel? vm;
    DiscordPresence? presence;

    internal static bool RestartRequested;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            // MAUY_DATA permet d'essayer le lecteur sans toucher à la vraie bibliothèque.
            var data = Environment.GetEnvironmentVariable("MAUY_DATA")
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MauY-song");
            var db = Path.Combine(data, "library.db");
            L.English = Settings.Load(db).Language == "en";   // avant tout texte
            engine = new MpvEngine();
            library = new Library(db);
            vm = new MainViewModel(engine, library, db, a => Dispatcher.BeginInvoke(a));
            watcher = new FolderWatcher(library);
            vm.FoldersChanged += watcher.Refresh;

            DispatcherUnhandledException += (_, args) =>
            {
                vm.Message = args.Exception.Message;
                args.Handled = true;
            };

            presence = new DiscordPresence { OnlineCovers = vm.DiscordCovers };
            void ShowOnDiscord(bool restart)
            {
                var listening = vm.DiscordEnabled && !vm.IsPaused ? vm.Playing : null;
                presence.Set(listening, restart ? 0 : vm.Position);
            }
            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == "DiscordCovers") presence.OnlineCovers = vm.DiscordCovers;
                else if (args.PropertyName is "Playing" or "DiscordEnabled") ShowOnDiscord(args.PropertyName == "Playing");
                else if (args.PropertyName == "IsPaused") ShowOnDiscord(false);
            };
            vm.Seeked += () => ShowOnDiscord(false);

            var main = new MainWindow(vm);
            main.Show();
            _ = library.ScanAsync();
            if (vm.AutoUpdate) _ = CheckForUpdate(main);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, L.T("MauY-song ne peut pas démarrer"), MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    // Silencieux tant qu'il n'y a rien de nouveau : la boîte n'apparaît que pour proposer l'installation.
    async Task CheckForUpdate(Window main) => await UpdateFlow.RunAsync(main, vm!);

    protected override void OnExit(ExitEventArgs e)
    {
        vm?.SaveState();
        watcher?.Dispose();
        presence?.Dispose();
        engine?.Dispose();
        library?.Dispose();
        if (RestartRequested && Environment.ProcessPath is { } exe) System.Diagnostics.Process.Start(exe);
        base.OnExit(e);
    }
}
