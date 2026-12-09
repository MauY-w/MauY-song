using System.Runtime.InteropServices;

namespace MauY.Audio;

static class MpvNative
{
    const string Dll = "libmpv-2";

    public const int Shutdown = 1, LogMessage = 2, StartFile = 6, EndFile = 7, FileLoaded = 8, PropertyChange = 22;
    public const int EndEof = 0, EndError = 4;

    [StructLayout(LayoutKind.Sequential)]
    public struct Event { public int Id; public int Error; public ulong UserData; public IntPtr Data; }

    [StructLayout(LayoutKind.Sequential)]
    public struct EndFileData { public int Reason; public int Error; }

    [StructLayout(LayoutKind.Sequential)]
    public struct LogData { public IntPtr Prefix; public IntPtr Level; public IntPtr Text; }

    [DllImport(Dll)] public static extern IntPtr mpv_create();
    [DllImport(Dll)] public static extern int mpv_initialize(IntPtr ctx);
    [DllImport(Dll)] public static extern void mpv_terminate_destroy(IntPtr ctx);
    [DllImport(Dll)] public static extern int mpv_set_option_string(IntPtr ctx, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);
    [DllImport(Dll)] public static extern int mpv_set_property_string(IntPtr ctx, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);
    [DllImport(Dll)] public static extern IntPtr mpv_get_property_string(IntPtr ctx, [MarshalAs(UnmanagedType.LPUTF8Str)] string name);
    [DllImport(Dll)] public static extern void mpv_free(IntPtr data);
    [DllImport(Dll)] public static extern int mpv_command(IntPtr ctx, IntPtr[] args);
    [DllImport(Dll)] public static extern int mpv_observe_property(IntPtr ctx, ulong userData, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, int format);
    [DllImport(Dll)] public static extern int mpv_request_log_messages(IntPtr ctx, [MarshalAs(UnmanagedType.LPUTF8Str)] string level);
    [DllImport(Dll)] public static extern IntPtr mpv_wait_event(IntPtr ctx, double timeout);
    [DllImport(Dll)] public static extern void mpv_wakeup(IntPtr ctx);

    /// <summary>Arguments séparés : un chemin n'est jamais interprété comme une commande.</summary>
    public static int Command(IntPtr ctx, params string[] args)
    {
        var pointers = new IntPtr[args.Length + 1];
        try
        {
            for (int i = 0; i < args.Length; i++) pointers[i] = Marshal.StringToCoTaskMemUTF8(args[i]);
            return mpv_command(ctx, pointers);
        }
        finally
        {
            foreach (var p in pointers) Marshal.FreeCoTaskMem(p);
        }
    }

    public static string? Get(IntPtr ctx, string name)
    {
        var p = mpv_get_property_string(ctx, name);
        if (p == IntPtr.Zero) return null;
        try { return Marshal.PtrToStringUTF8(p); }
        finally { mpv_free(p); }
    }
}
