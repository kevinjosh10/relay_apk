using System.Diagnostics;
using System.Text;
using static Relay.Engine.Platform.NativeMethods;

namespace Relay.Engine.Platform;

/// <summary>A visible top-level window the user could switch to.</summary>
public sealed record WindowInfo(IntPtr Handle, string Title, string ProcessName, int ProcessId);

/// <summary>Finds, focuses and closes top-level windows, and reports what actually happened.</summary>
public static class WindowManager
{
    private static readonly HashSet<string> ShellClasses = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd"];

    /// <summary>Windows a person would see in Alt+Tab, excluding this process.</summary>
    public static IReadOnlyList<WindowInfo> VisibleWindows()
    {
        int self = Environment.ProcessId;
        var result = new List<WindowInfo>();
        EnumWindows((hWnd, _) =>
        {
            if (!IsSwitchable(hWnd))
            {
                return true;
            }
            GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid == self)
            {
                return true;
            }
            result.Add(new WindowInfo(hWnd, Title(hWnd), ProcessName((int)pid), (int)pid));
            return true;
        }, IntPtr.Zero);
        return result;
    }

    public static WindowInfo? Foreground()
    {
        IntPtr hWnd = GetForegroundWindow();
        if (hWnd == IntPtr.Zero)
        {
            return null;
        }
        GetWindowThreadProcessId(hWnd, out uint pid);
        return new WindowInfo(hWnd, Title(hWnd), ProcessName((int)pid), (int)pid);
    }

    /// <summary>Restores and focuses a window, then checks it really is in front.</summary>
    public static bool Focus(IntPtr hWnd)
    {
        if (IsIconic(hWnd))
        {
            ShowWindow(hWnd, SW_RESTORE);
        }
        if (SetForegroundWindow(hWnd) && GetForegroundWindow() == hWnd)
        {
            return true;
        }
        // Windows limits which process may change the foreground window. The user asked for this
        // switch, so join the current foreground thread's input queue for the request (a standard,
        // documented technique) and try once more. The result is checked, not assumed.
        IntPtr current = GetForegroundWindow();
        uint currentThread = GetWindowThreadProcessId(current, out _);
        uint ownThread = GetCurrentThreadId();
        bool attached = currentThread != 0 && currentThread != ownThread && AttachThreadInput(ownThread, currentThread, true);
        try
        {
            BringWindowToTop(hWnd);
            SetForegroundWindow(hWnd);
        }
        finally
        {
            if (attached)
            {
                AttachThreadInput(ownThread, currentThread, false);
            }
        }
        return GetForegroundWindow() == hWnd;
    }

    /// <summary>Asks a window to close the way its own close button would (it may prompt to save).</summary>
    public static bool RequestClose(IntPtr hWnd)
    {
        if (IsShellWindow(hWnd))
        {
            return false;
        }
        return PostMessage(hWnd, WM_CLOSE, UIntPtr.Zero, IntPtr.Zero);
    }

    public static bool Exists(IntPtr hWnd) => IsWindow(hWnd);

    public static bool IsShellWindow(IntPtr hWnd) => ShellClasses.Contains(ClassName(hWnd));

    private static bool IsSwitchable(IntPtr hWnd)
    {
        if (!IsWindowVisible(hWnd) || GetWindow(hWnd, GW_OWNER) != IntPtr.Zero)
        {
            return false;
        }
        if ((GetWindowLongPtr(hWnd, GWL_EXSTYLE).ToInt64() & WS_EX_TOOLWINDOW) != 0)
        {
            return false;
        }
        if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
        {
            return false; // suspended Store app frames, windows on other virtual desktops
        }
        return Title(hWnd).Length > 0 && !IsShellWindow(hWnd);
    }

    private static string Title(IntPtr hWnd)
    {
        var sb = new StringBuilder(512);
        GetWindowText(hWnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private static string ClassName(IntPtr hWnd)
    {
        var sb = new StringBuilder(256);
        GetClassName(hWnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private static string ProcessName(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            return p.ProcessName;
        }
        catch (ArgumentException)
        {
            return string.Empty; // process exited
        }
        catch (InvalidOperationException)
        {
            return string.Empty;
        }
    }
}
