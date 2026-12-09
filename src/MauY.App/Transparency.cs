using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MauY.App;

/// <summary>
/// Rend toute une fenêtre translucide, barre de titre comprise. Window.Opacity ne suffit pas :
/// il n'agit sur le bureau que pour les fenêtres sans bordure.
/// </summary>
static partial class Transparency
{
    const int ExStyle = -20, Layered = 0x80000, UseAlpha = 2, StyleChanging = 0x7C;

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static partial nint GetWindowLongPtr(nint window, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static partial nint SetWindowLongPtr(nint window, int index, nint value);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(nint window, uint colorKey, byte alpha, uint flags);

    delegate nint Subclass(nint window, uint message, nint which, nint styles, nint id, nint data);

    [LibraryImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowSubclass(nint window, nint procedure, nint id, nint data);

    [LibraryImport("comctl32.dll")]
    private static partial nint DefSubclassProc(nint window, uint message, nint which, nint styles);

    // WPF retire le style « translucide » des fenêtres qu'il croit opaques. Un sous-classement
    // passe après lui : on le laisse faire, puis on remet le style.
    static readonly Subclass KeepLayered = (window, message, which, styles, _, _) =>
    {
        var result = DefSubclassProc(window, message, which, styles);
        if (message == StyleChanging && (int)which == ExStyle)
            Marshal.WriteInt32(styles, 4, Marshal.ReadInt32(styles, 4) | Layered);   // STYLESTRUCT.styleNew
        return result;
    };

    /// <summary>Applique le réglage maintenant et à chaque fois qu'il change.</summary>
    public static void Follow(Window window, MainViewModel vm, Func<double> level, string property)
    {
        void Apply()
        {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == 0) return;
            var style = GetWindowLongPtr(handle, ExStyle);
            if ((style & Layered) == 0)
            {
                if (level() >= 1) return;   // opaque : on ne touche pas à la fenêtre
                SetWindowSubclass(handle, Marshal.GetFunctionPointerForDelegate(KeepLayered), 1, 0);
                SetWindowLongPtr(handle, ExStyle, style | Layered);
            }
            SetLayeredWindowAttributes(handle, 0, (byte)Math.Round(level() * 255), UseAlpha);
        }
        PropertyChangedEventHandler changed = (_, e) => { if (e.PropertyName == property) Apply(); };
        vm.PropertyChanged += changed;
        window.Closed += (_, _) => vm.PropertyChanged -= changed;
        window.SourceInitialized += (_, _) => Apply();
    }
}
