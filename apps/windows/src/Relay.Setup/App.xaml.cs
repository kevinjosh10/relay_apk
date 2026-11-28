using System.Diagnostics;
using System.Reflection;
using System.Windows;

namespace Relay.Setup;

/// <summary>
/// RelaySetup.exe — installs, updates or removes Relay for the current user, with no administrator
/// rights. <c>--uninstall</c> removes it (as Apps &amp; features does); <c>--quiet</c> runs without a
/// window and reports through the exit code (0 ok, 1 failed, 2 nothing to install).
/// </summary>
public partial class App : Application
{
    internal const string PayloadName = "relay-payload.zip";

    internal static string Version =>
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "0.0.0";

    internal static Stream? OpenPayload() => Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadName);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool uninstall = e.Args.Contains("--uninstall");
        bool quiet = e.Args.Contains("--quiet");
        var layout = InstallLayout.ForCurrentUser();

        // A program can't delete itself while running: the uninstaller re-launches from a temp copy.
        if (uninstall && !e.Args.Contains("--from-temp") && IsInside(Environment.ProcessPath, layout.Root))
        {
            string copy = Path.Combine(Path.GetTempPath(), $"RelayUninstall-{Guid.NewGuid():N}.exe");
            File.Copy(Environment.ProcessPath!, copy);
            Process.Start(new ProcessStartInfo(copy) { UseShellExecute = false, ArgumentList = { "--uninstall", "--from-temp" } }
                .WithQuiet(quiet));
            Shutdown(0);
            return;
        }

        var installer = new Installer(layout, new WindowsIntegration());
        if (quiet)
        {
            Shutdown(RunQuiet(installer, uninstall, e.Args.Contains("--delete-data"), e.Args.Contains("--no-autostart")));
            return;
        }
        var window = new SetupWindow(installer, uninstall ? SetupMode.Uninstall : SetupMode.Install);
        MainWindow = window;
        window.Show();
    }

    private static int RunQuiet(Installer installer, bool uninstall, bool deleteData, bool noAutostart)
    {
        try
        {
            if (uninstall)
            {
                installer.Uninstall(deleteData);
                return 0;
            }
            using Stream? payload = OpenPayload();
            if (payload is null)
            {
                return 2;
            }
            installer.Install(payload, Version, Environment.ProcessPath, new InstallOptions(StartAtSignIn: !noAutostart));
            return 0;
        }
        catch (Exception ex) when (ex is InstallException or IOException or UnauthorizedAccessException)
        {
            return 1;
        }
    }

    private static bool IsInside(string? file, string dir) =>
        file is not null && Path.GetFullPath(file).StartsWith(Path.GetFullPath(dir).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
}

internal static class StartInfoExtensions
{
    public static ProcessStartInfo WithQuiet(this ProcessStartInfo info, bool quiet)
    {
        if (quiet)
        {
            info.ArgumentList.Add("--quiet");
        }
        return info;
    }
}
