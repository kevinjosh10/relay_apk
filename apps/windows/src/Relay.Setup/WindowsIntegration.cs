using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Microsoft.Win32;

namespace Relay.Setup;

/// <summary>The real per-user system changes: HKCU registry, Start menu shortcut, Credential Manager.</summary>
public sealed partial class WindowsIntegration : ISystemIntegration
{
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Relay";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string KeyPrefix = "Relay/provider/"; // same prefix as Relay.Engine's CredentialStore

    public bool CloseRunningRelay(string appDir, TimeSpan wait)
    {
        string dir = Path.GetFullPath(appDir).TrimEnd('\\') + "\\";
        List<Process> running = Process.GetProcessesByName("Relay").Where(p => IsUnder(p, dir)).ToList();
        foreach (Process p in running)
        {
            p.CloseMainWindow(); // the workspace window; the tray keeps the app alive, so it may not exit
        }
        DateTime until = DateTime.UtcNow + wait;
        foreach (Process p in running)
        {
            if (!p.WaitForExit((int)Math.Max(0, (until - DateTime.UtcNow).TotalMilliseconds)))
            {
                // Relay keeps nothing unsaved in memory (history is written as it happens), so ending it is safe.
                p.Kill();
                p.WaitForExit(3000);
            }
        }
        return Process.GetProcessesByName("Relay").All(p => !IsUnder(p, dir));
    }

    private static bool IsUnder(Process p, string dir)
    {
        try
        {
            return p.MainModule?.FileName is { } file && file.StartsWith(dir, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false; // another user's process or already gone
        }
    }

    public void CreateShortcut(string shortcutPath, string target, string arguments, string description)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(shortcutPath)!);
        var link = (IShellLinkW)new ShellLink();
        try
        {
            link.SetPath(target);
            link.SetArguments(arguments);
            link.SetDescription(description);
            link.SetWorkingDirectory(Path.GetDirectoryName(target)!);
            link.SetIconLocation(target, 0);
            ((IPersistFile)link).Save(shortcutPath, true);
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
    }

    public void DeleteShortcut(string shortcutPath)
    {
        if (File.Exists(shortcutPath))
        {
            File.Delete(shortcutPath);
        }
    }

    public void SetStartAtSignIn(string? command)
    {
        using RegistryKey run = Registry.CurrentUser.CreateSubKey(RunKey);
        if (command is null)
        {
            run.DeleteValue("Relay", throwOnMissingValue: false);
        }
        else
        {
            run.SetValue("Relay", command);
        }
    }

    public void RegisterUninstall(UninstallEntry e)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKey);
        key.SetValue("DisplayName", e.DisplayName);
        key.SetValue("DisplayVersion", e.Version);
        key.SetValue("Publisher", e.Publisher);
        key.SetValue("InstallLocation", e.InstallLocation);
        key.SetValue("DisplayIcon", e.DisplayIcon);
        key.SetValue("UninstallString", e.UninstallCommand);
        key.SetValue("QuietUninstallString", e.QuietUninstallCommand);
        key.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, e.EstimatedSizeKb), RegistryValueKind.DWord);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture));
    }

    public void UnregisterUninstall() => Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, throwOnMissingSubKey: false);

    public int DeleteSavedKeys()
    {
        var targets = new List<string>();
        if (CredEnumerate(KeyPrefix + "*", 0, out int count, out IntPtr list))
        {
            try
            {
                for (int i = 0; i < count; i++)
                {
                    IntPtr cred = Marshal.ReadIntPtr(list, i * IntPtr.Size);
                    // CREDENTIALW: Flags (4), Type (4), TargetName (pointer) ...
                    string? name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(cred, 8));
                    if (name is not null && name.StartsWith(KeyPrefix, StringComparison.Ordinal))
                    {
                        targets.Add(name);
                    }
                }
            }
            finally
            {
                CredFree(list);
            }
        }
        return targets.Count(t => CredDelete(t, 1 /* CRED_TYPE_GENERIC */, 0));
    }

    [LibraryImport("advapi32.dll", EntryPoint = "CredEnumerateW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredEnumerate(string filter, int flags, out int count, out IntPtr credentials);

    [LibraryImport("advapi32.dll", EntryPoint = "CredDeleteW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CredDelete(string target, int type, int flags);

    [LibraryImport("advapi32.dll")]
    private static partial void CredFree(IntPtr buffer);

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder file, int max, IntPtr findData, uint flags);
        void GetIDList(out IntPtr idList);
        void SetIDList(IntPtr idList);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder name, int max);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder dir, int max);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder args, int max);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out short hotkey);
        void SetHotkey(short hotkey);
        void GetShowCmd(out int showCmd);
        void SetShowCmd(int showCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder path, int max, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr hwnd, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }
}
