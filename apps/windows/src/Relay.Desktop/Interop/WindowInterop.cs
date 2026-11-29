using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Relay.Desktop.Interop;

internal static partial class WindowInterop
{
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x00000080;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static partial IntPtr GetWindowLongPtr(IntPtr hWnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static partial IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>
    /// The notch must never take focus from the app the user is working in (otherwise "type hello"
    /// would type into Relay) and must stay out of Alt+Tab.
    /// </summary>
    public static void MakeNonActivatingOverlay(Window window)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
    }

    /// <summary>Overlay that never takes focus or input (the highlight outline).</summary>
    public static void MakeClickThroughOverlay(Window window)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_LAYERED));
    }

    /// <summary>Move/size a window in physical screen pixels (UI Automation coordinates), topmost, without activating it.</summary>
    public static void PlaceInPixels(Window window, int x, int y, int width, int height)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        SetWindowPos(hwnd, new IntPtr(-1) /* HWND_TOPMOST */, x, y, Math.Max(width, 1), Math.Max(height, 1), 0x0010 /* SWP_NOACTIVATE */);
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    private const long WS_EX_TRANSPARENT = 0x00000020, WS_EX_LAYERED = 0x00080000;

    /// <summary>Dark title bar to match the dark-only app.</summary>
    public static void UseDarkTitleBar(Window window)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        int on = 1;
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int));
    }

    /// <summary>Load an SVG-style outline (wordmark, mark) shipped next to the app as path data.</summary>
    public static Geometry LoadOutline(string fileName, bool nonZero)
    {
        string path = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", fileName);
        Geometry g = Geometry.Parse((nonZero ? "F1 " : "F0 ") + System.IO.File.ReadAllText(path).Trim());
        g.Freeze();
        return g;
    }
}
