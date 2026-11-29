using System.Runtime.InteropServices;

namespace Relay.Engine.Platform;

/// <summary>Whether a screen reader (NVDA, Narrator, JAWS) is running — Windows' SPI_GETSCREENREADER flag.</summary>
public static partial class NativeScreenReader
{
    private const uint SPI_GETSCREENREADER = 0x0046;

    public static bool IsRunning() => SystemParametersInfo(SPI_GETSCREENREADER, 0, out int on, 0) && on != 0;

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(uint action, uint param, out int value, uint winIni);
}
