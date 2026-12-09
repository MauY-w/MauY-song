using System.Diagnostics;
using System.Net.Http;
using System.Windows;
using MauY.Core;

namespace MauY.App;

/// <summary>Cherche une mise à jour, la propose, puis la télécharge et relance l'application.</summary>
static class UpdateFlow
{
    public const string Project = "https://github.com/MauY-w/MauY-song";

    public static void OpenProject() =>
        Process.Start(new ProcessStartInfo(Project) { UseShellExecute = true });

    /// <summary>Renvoie une phrase d'état. <paramref name="owner"/> sert aux boîtes de dialogue.</summary>
    public static async Task<string> RunAsync(Window? owner, MainViewModel vm)
    {
        UpdateInfo? update;
        try { update = await vm.CheckUpdateAsync(); }
        catch (Exception e) when (e is IOException or InvalidOperationException) { update = null; }
        if (update is null) return L.T("Vous avez la dernière version.");

        var size = Math.Max(1, update.Size / 1048576);
        var window = new UpdateWindow(owner ?? Application.Current.MainWindow, size, async () =>
        {
            try
            {
                var exe = Environment.ProcessPath;
                if (exe is null || Path.GetFileName(exe).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(L.T("Lance MauY-song.exe pour pouvoir se mettre à jour."));
                var work = Path.Combine(Path.GetTempPath(), "MauY-song-update");
                var source = await vm.Updater.DownloadAsync(update, work);
                Updater.Apply(source, AppContext.BaseDirectory.TrimEnd('\\', '/'), Environment.ProcessId, exe);
                vm.MarkInstalled(update);
                return null;
            }
            catch (Exception e) when (e is IOException or HttpRequestException or InvalidOperationException or InvalidDataException or TaskCanceledException)
            {
                return e.Message;
            }
        });
        window.ShowDialog();
        if (!window.Installed) return L.T("Une mise à jour est disponible.");
        Application.Current.Shutdown();
        return L.T("Installation en cours…");
    }
}
