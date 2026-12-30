using System.Runtime.InteropServices;
using Avalonia;

namespace BadDerelict.App;

/// <summary>
/// Endless mouse movement for looking around: every frame, reads how far the pointer got from a fixed spot and puts it back.
/// Avalonia has nothing for this. Only Windows is supported; elsewhere the viewport falls back to dragging.
/// </summary>
internal static partial class MouseLook
{
    public static bool Supported => OperatingSystem.IsWindows();

    public static Vector Take(PixelPoint home)
    {
        if (!Supported || !GetCursorPos(out var p)) return default;
        SetCursorPos(home.X, home.Y); return new(p.X - home.X, p.Y - home.Y);
    }
    public static void Rest(PixelPoint home) { if (Supported) SetCursorPos(home.X, home.Y); }

    private struct Point { public int X, Y; }
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetCursorPos(out Point p);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool SetCursorPos(int x, int y);
}
