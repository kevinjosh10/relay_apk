using System.Runtime.InteropServices;
using static Relay.Engine.Platform.NativeMethods;

namespace Relay.Engine.Platform;

/// <summary>Keyboard input via SendInput. Used only after policy allowed the action and the target window was re-checked.</summary>
public static class Keyboard
{
    public const ushort VK_MEDIA_NEXT_TRACK = 0xB0, VK_MEDIA_PREV_TRACK = 0xB1, VK_MEDIA_PLAY_PAUSE = 0xB3;

    /// <summary>Types text as Unicode characters. Never presses Enter: line breaks become spaces.</summary>
    public static bool TypeText(string text)
    {
        string safe = text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
        var inputs = new List<INPUT>(safe.Length * 2);
        foreach (char c in safe)
        {
            inputs.Add(Unicode(c, keyUp: false));
            inputs.Add(Unicode(c, keyUp: true));
        }
        return Send(inputs.ToArray());
    }

    public static bool Tap(ushort virtualKey) =>
        Send([Virtual(virtualKey, keyUp: false), Virtual(virtualKey, keyUp: true)]);

    /// <summary>A modifier chord such as Alt+Left or Win+D (modifier down, key, both up).</summary>
    public static bool Chord(ushort modifier, ushort key) =>
        Send([Virtual(modifier, keyUp: false), Virtual(key, keyUp: false), Virtual(key, keyUp: true), Virtual(modifier, keyUp: true)]);

    private static bool Send(INPUT[] inputs)
    {
        if (inputs.Length == 0)
        {
            return true;
        }
        uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
        return sent == inputs.Length;
    }

    private static INPUT Unicode(char c, bool keyUp) => new()
    {
        type = INPUT_KEYBOARD,
        u = new InputUnion { ki = new KEYBDINPUT { wScan = c, dwFlags = KEYEVENTF_UNICODE | (keyUp ? KEYEVENTF_KEYUP : 0) } },
    };

    private static INPUT Virtual(ushort vk, bool keyUp) => new()
    {
        type = INPUT_KEYBOARD,
        u = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = keyUp ? KEYEVENTF_KEYUP : 0 } },
    };
}
