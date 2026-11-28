using static Relay.Engine.Platform.NativeMethods;

namespace Relay.Engine.Platform;

/// <summary>
/// A system-wide hotkey (default Ctrl+Alt+Space) on its own message-loop thread.
/// Registration can fail when another app owns the chord; that is reported, never ignored.
/// </summary>
public sealed class GlobalHotkey : IDisposable
{
    public const uint VK_SPACE = 0x20;
    private const int HotkeyId = 0x5245; // "RE"

    private readonly Thread _thread;
    private readonly TaskCompletionSource<bool> _registered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private uint _threadId;

    public event Action? Pressed;

    public string Description { get; }

    public GlobalHotkey(uint modifiers = MOD_CONTROL | MOD_ALT, uint key = VK_SPACE, string description = "Ctrl + Alt + Space")
    {
        Description = description;
        _thread = new Thread(() => Loop(modifiers | MOD_NOREPEAT, key)) { IsBackground = true, Name = "relay-hotkey" };
        _thread.Start();
    }

    /// <summary>True once the hotkey is registered; false if another application already owns it.</summary>
    public Task<bool> Registered => _registered.Task;

    private void Loop(uint modifiers, uint key)
    {
        _threadId = GetCurrentThreadId();
        bool ok = RegisterHotKey(IntPtr.Zero, HotkeyId, modifiers, key);
        _registered.TrySetResult(ok);
        if (!ok)
        {
            return;
        }
        try
        {
            while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.message == WM_HOTKEY && (int)msg.wParam == HotkeyId)
                {
                    Pressed?.Invoke();
                }
            }
        }
        finally
        {
            UnregisterHotKey(IntPtr.Zero, HotkeyId);
        }
    }

    public void Dispose()
    {
        if (_threadId != 0)
        {
            PostThreadMessage(_threadId, WM_QUIT, UIntPtr.Zero, IntPtr.Zero);
        }
        _thread.Join(TimeSpan.FromSeconds(2));
    }
}
