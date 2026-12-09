using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MauY.App;

/// <summary>Touches multimédia du clavier, même quand la fenêtre est en arrière-plan.</summary>
static class MediaKeys
{
    const int WmHotKey = 0x0312;

    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

    public static void Register(Window window, MainViewModel vm)
    {
        var source = (HwndSource)PresentationSource.FromVisual(window)!;
        // L'identifiant est le code de la touche. Échec silencieux si une autre application la détient.
        foreach (var key in new[] { 0xB0, 0xB1, 0xB2, 0xB3 }) RegisterHotKey(source.Handle, key, 0, (uint)key);
        source.AddHook((IntPtr _, int message, IntPtr id, IntPtr _, ref bool handled) =>
        {
            if (message != WmHotKey) return IntPtr.Zero;
            handled = true;
            switch ((int)id)
            {
                case 0xB0: vm.Next(); break;
                case 0xB1: vm.Previous(); break;
                case 0xB2: vm.Stop(); break;
                case 0xB3: vm.TogglePause(); break;
            }
            return IntPtr.Zero;
        });
    }
}
