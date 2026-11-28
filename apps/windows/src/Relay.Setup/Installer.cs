using System.IO.Compression;

namespace Relay.Setup;

/// <summary>Everything the installer changes outside its own folder, behind one seam so tests never touch the real system.</summary>
public interface ISystemIntegration
{
    /// <summary>Asks running copies of Relay from <paramref name="appDir"/> to quit; true when none are left.</summary>
    bool CloseRunningRelay(string appDir, TimeSpan wait);
    void CreateShortcut(string shortcutPath, string target, string arguments, string description);
    void DeleteShortcut(string shortcutPath);
    void SetStartAtSignIn(string? command);
    void RegisterUninstall(UninstallEntry entry);
    void UnregisterUninstall();
    /// <summary>Removes Relay's API keys from Windows Credential Manager; returns how many.</summary>
    int DeleteSavedKeys();
}

/// <summary>What "Apps &amp; features" shows for Relay.</summary>
public sealed record UninstallEntry(string DisplayName, string Version, string Publisher, string InstallLocation,
    string DisplayIcon, string UninstallCommand, string QuietUninstallCommand, long EstimatedSizeKb);

/// <summary>Where Relay lives for this user. No administrator rights are needed for any of it.</summary>
public sealed record InstallLayout(string Root, string StartMenuDir, string UserDataDir)
{
    public static InstallLayout ForCurrentUser() => new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Relay"),
        Environment.GetFolderPath(Environment.SpecialFolder.Programs),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Relay"));

    public string AppDir => Path.Combine(Root, "app");
    public string AppExe => Path.Combine(AppDir, "Relay.exe");
    public string SetupExe => Path.Combine(Root, "RelaySetup.exe");
    public string Shortcut => Path.Combine(StartMenuDir, "Relay.lnk");
}

public sealed record InstallOptions(bool StartAtSignIn);

/// <summary>Installs, updates and removes Relay for the current user.</summary>
public sealed class Installer(InstallLayout layout, ISystemIntegration system, Action<string>? report = null)
{
    public InstallLayout Layout => layout;

    public bool IsInstalled => File.Exists(layout.AppExe);

    /// <summary>
    /// Unpacks the app next to the current one and swaps it in, so a failed update leaves the
    /// installed version working. <paramref name="setupSource"/> is copied in for uninstalling.
    /// </summary>
    public void Install(Stream payloadZip, string version, string? setupSource, InstallOptions options)
    {
        Directory.CreateDirectory(layout.Root);
        report?.Invoke("Closing Relay if it is running…");
        if (!system.CloseRunningRelay(layout.AppDir, TimeSpan.FromSeconds(8)))
        {
            throw new InstallException("Relay is still running. Quit it from the notification area, then try again.");
        }

        string staging = Path.Combine(layout.Root, "app.new");
        string previous = Path.Combine(layout.Root, "app.old");
        DeleteDirectory(staging);
        DeleteDirectory(previous);

        report?.Invoke("Copying Relay…");
        ExtractSafely(payloadZip, staging);
        if (!File.Exists(Path.Combine(staging, "Relay.exe")))
        {
            DeleteDirectory(staging);
            throw new InstallException("This installer is damaged: Relay.exe is missing inside it.");
        }

        if (Directory.Exists(layout.AppDir))
        {
            Directory.Move(layout.AppDir, previous);
        }
        try
        {
            Directory.Move(staging, layout.AppDir);
        }
        catch (IOException)
        {
            if (Directory.Exists(previous) && !Directory.Exists(layout.AppDir))
            {
                Directory.Move(previous, layout.AppDir); // put the working version back
            }
            throw;
        }
        DeleteDirectory(previous);

        if (setupSource is not null && !PathsEqual(setupSource, layout.SetupExe))
        {
            File.Copy(setupSource, layout.SetupExe, overwrite: true);
        }

        report?.Invoke("Adding Relay to the Start menu…");
        system.CreateShortcut(layout.Shortcut, layout.AppExe, string.Empty, "Relay: voice control for your computer");
        system.SetStartAtSignIn(options.StartAtSignIn ? $"\"{layout.AppExe}\" --background" : null);
        system.RegisterUninstall(new UninstallEntry(
            "Relay", version, "Relay", layout.Root, layout.AppExe,
            $"\"{layout.SetupExe}\" --uninstall", $"\"{layout.SetupExe}\" --uninstall --quiet",
            DirectorySizeKb(layout.AppDir)));
        report?.Invoke("Relay is installed.");
    }

    /// <summary>Removes Relay. History, settings and keys stay unless <paramref name="deleteUserData"/>.</summary>
    public UninstallResult Uninstall(bool deleteUserData)
    {
        report?.Invoke("Closing Relay if it is running…");
        if (!system.CloseRunningRelay(layout.AppDir, TimeSpan.FromSeconds(8)))
        {
            throw new InstallException("Relay is still running. Quit it from the notification area, then try again.");
        }
        report?.Invoke("Removing Relay…");
        system.SetStartAtSignIn(null);
        system.DeleteShortcut(layout.Shortcut);
        system.UnregisterUninstall();
        DeleteDirectory(layout.AppDir);
        DeleteDirectory(Path.Combine(layout.Root, "app.new"));
        DeleteDirectory(Path.Combine(layout.Root, "app.old"));

        int keys = 0;
        if (deleteUserData)
        {
            DeleteDirectory(layout.UserDataDir);
            keys = system.DeleteSavedKeys();
        }
        // RelaySetup.exe itself may be the running uninstaller; it is removed when it can be.
        TryDelete(layout.SetupExe);
        TryDeleteEmptyDirectory(layout.Root);
        report?.Invoke("Relay is removed.");
        return new UninstallResult(deleteUserData, keys);
    }

    /// <summary>Extracts a zip, refusing entries that would land outside <paramref name="target"/>.</summary>
    internal static void ExtractSafely(Stream zip, string target)
    {
        string root = Path.GetFullPath(target) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(root);
        using var archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string dest = Path.GetFullPath(Path.Combine(root, entry.FullName));
            if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                throw new InstallException($"This installer is damaged: “{entry.FullName}” points outside the install folder.");
            }
            if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
            {
                Directory.CreateDirectory(dest);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            entry.ExtractToFile(dest, overwrite: true);
        }
    }

    private static long DirectorySizeKb(string dir) =>
        Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) / 1024 : 0;

    private static bool PathsEqual(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    private static void DeleteDirectory(string dir)
    {
        if (Directory.Exists(dir))
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // still running: the uninstaller copy in %TEMP% is what deletes it (see App)
        }
    }

    private static void TryDeleteEmptyDirectory(string dir)
    {
        try
        {
            if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
            {
                Directory.Delete(dir);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}

public sealed record UninstallResult(bool UserDataDeleted, int KeysDeleted);

/// <summary>A problem the user can act on; the message is shown and spoken as is.</summary>
public sealed class InstallException(string message) : Exception(message);
