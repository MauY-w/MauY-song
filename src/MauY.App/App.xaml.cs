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

            new MainWindow(vm).Show();
            _ = library.ScanAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, L.T("MauY-song ne peut pas démarrer"), MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        vm?.SaveState();
        watcher?.Dispose();
        engine?.Dispose();
        library?.Dispose();
        if (RestartRequested && Environment.ProcessPath is { } exe) System.Diagnostics.Process.Start(exe);
        base.OnExit(e);
    }
}
