using System.Runtime.InteropServices;
using static Relay.Engine.Platform.NativeMethods;

namespace Relay.Engine.Platform;

/// <summary>Mouse input for controls that have no UI Automation pattern (used only after policy allowed the step).</summary>
public static class Mouse
{
    public static bool Click(int x, int y, bool right)
    {
        if (!SetCursorPos(x, y))
        {
            return false;
        }
        uint down = right ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_LEFTDOWN;
        uint up = right ? MOUSEEVENTF_RIGHTUP : MOUSEEVENTF_LEFTUP;
        return Send([Button(down), Button(up)]);
    }

    /// <summary>Wheel notches at a point (positive = up / left).</summary>
    public static bool Wheel(int x, int y, int notches, bool horizontal)
    {
        if (!SetCursorPos(x, y))
        {
            return false;
        }
        var input = new INPUT
        {
            type = INPUT_MOUSE,
            u = new InputUnion { mi = new MOUSEINPUT { mouseData = unchecked((uint)(notches * 120)), dwFlags = horizontal ? MOUSEEVENTF_HWHEEL : MOUSEEVENTF_WHEEL } },
        };
        return Send([input]);
    }

    private static INPUT Button(uint flag) => new() { type = INPUT_MOUSE, u = new InputUnion { mi = new MOUSEINPUT { dwFlags = flag } } };

    private static bool Send(INPUT[] inputs) => SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>()) == inputs.Length;
}
