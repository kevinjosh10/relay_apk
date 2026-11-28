using System.Diagnostics;

namespace Relay.Engine.Platform;

/// <summary>An application listed in the Start menu (desktop and Store apps alike).</summary>
/// <param name="Name">Display name, e.g. "Notepad".</param>
/// <param name="AppId">Shell parsing name: an AppUserModelID or a known-folder path.</param>
public sealed record InstalledApp(string Name, string AppId);

/// <summary>
/// Installed applications, read from the shell's AppsFolder (what the Start menu shows).
/// Relay only ever launches an entry from this list — never a name typed or spoken verbatim,
/// and never through a command shell.
/// </summary>
public sealed class AppCatalog
{
    private IReadOnlyList<InstalledApp> _apps = [];
    private DateTime _loadedAt = DateTime.MinValue;
    private static readonly TimeSpan Freshness = TimeSpan.FromMinutes(5);

    public IReadOnlyList<InstalledApp> Apps
    {
        get
        {
            if (DateTime.UtcNow - _loadedAt > Freshness)
            {
                Refresh();
            }
            return _apps;
        }
    }

    public void Refresh()
    {
        _apps = RunSta(Enumerate);
        _loadedAt = DateTime.UtcNow;
    }

    /// <summary>Launch through the shell's AppsFolder, the same route the Start menu uses.</summary>
    public static Process? Launch(InstalledApp app)
    {
        var psi = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
        psi.ArgumentList.Add($"shell:AppsFolder\\{app.AppId}");
        return Process.Start(psi);
    }

    private static List<InstalledApp> Enumerate()
    {
        var apps = new List<InstalledApp>();
        Type? shellType = Type.GetTypeFromProgID("Shell.Application");
        if (shellType is null)
        {
            return apps;
        }
        dynamic shell = Activator.CreateInstance(shellType)!;
        try
        {
            dynamic folder = shell.NameSpace("shell:AppsFolder");
            foreach (dynamic item in folder.Items())
            {
                string name = item.Name;
                string id = item.Path;
                if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(id) && !IsNoise(name))
                {
                    apps.Add(new InstalledApp(name.Trim(), id));
                }
            }
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
        }
        return apps
            .GroupBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Uninstallers, readmes and help links clutter the Start menu and are never what "open X" means.</summary>
    private static bool IsNoise(string name) =>
        name.Contains("uninstall", StringComparison.OrdinalIgnoreCase)
        || name.Contains("readme", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(" help", StringComparison.OrdinalIgnoreCase)
        || name.Contains("documentation", StringComparison.OrdinalIgnoreCase);

    private static T RunSta<T>(Func<T> work)
    {
        T result = default!;
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                result = work();
            }
            catch (Exception e)
            {
                error = e;
            }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error is not null)
        {
            throw new InvalidOperationException("Could not read the installed app list.", error);
        }
        return result;
    }
}
