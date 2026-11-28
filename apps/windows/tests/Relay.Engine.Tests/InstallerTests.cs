using System.IO.Compression;
using Relay.Setup;

namespace Relay.Engine.Tests;

/// <summary>
/// Installer logic against temporary folders. System changes (registry, shortcut, Credential Manager,
/// processes) go to a recorder, so these tests never touch the real machine.
/// </summary>
public sealed class InstallerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("relay-setup-").FullName;
    private readonly RecordingSystem _system = new();

    private InstallLayout Layout => new(Path.Combine(_root, "Programs", "Relay"), Path.Combine(_root, "StartMenu"), Path.Combine(_root, "UserData"));

    private static MemoryStream Payload(params (string Name, string Content)[] files)
    {
        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach ((string name, string content) in files)
            {
                using var w = new StreamWriter(zip.CreateEntry(name).Open());
                w.Write(content);
            }
        }
        ms.Position = 0;
        return ms;
    }

    [Fact]
    public void Install_puts_the_app_in_place_and_registers_it()
    {
        var installer = new Installer(Layout, _system);
        installer.Install(Payload(("Relay.exe", "v1"), ("Assets/relay.ico", "icon")), "0.1.0", null, new InstallOptions(StartAtSignIn: true));

        Assert.Equal("v1", File.ReadAllText(Layout.AppExe));
        Assert.True(File.Exists(Path.Combine(Layout.AppDir, "Assets", "relay.ico")));
        Assert.Equal(Layout.Shortcut, _system.Shortcut);
        Assert.Equal($"\"{Layout.AppExe}\" --background", _system.StartCommand);
        Assert.NotNull(_system.Entry);
        Assert.Equal("0.1.0", _system.Entry!.Version);
        Assert.Contains("--uninstall", _system.Entry.UninstallCommand);
    }

    [Fact]
    public void Update_replaces_the_app_and_keeps_user_data()
    {
        var installer = new Installer(Layout, _system);
        installer.Install(Payload(("Relay.exe", "v1"), ("old-only.dll", "x")), "0.1.0", null, new InstallOptions(true));
        Directory.CreateDirectory(Layout.UserDataDir);
        File.WriteAllText(Path.Combine(Layout.UserDataDir, "history.db"), "mine");

        installer.Install(Payload(("Relay.exe", "v2")), "0.2.0", null, new InstallOptions(StartAtSignIn: false));

        Assert.Equal("v2", File.ReadAllText(Layout.AppExe));
        Assert.False(File.Exists(Path.Combine(Layout.AppDir, "old-only.dll")));
        Assert.Equal("mine", File.ReadAllText(Path.Combine(Layout.UserDataDir, "history.db")));
        Assert.Null(_system.StartCommand);
        Assert.False(Directory.Exists(Path.Combine(Layout.Root, "app.old")));
    }

    [Fact]
    public void A_damaged_payload_leaves_the_installed_version_working()
    {
        var installer = new Installer(Layout, _system);
        installer.Install(Payload(("Relay.exe", "v1")), "0.1.0", null, new InstallOptions(true));

        Assert.Throws<InstallException>(() => installer.Install(Payload(("readme.txt", "no exe")), "0.2.0", null, new InstallOptions(true)));

        Assert.Equal("v1", File.ReadAllText(Layout.AppExe));
    }

    [Fact]
    public void Zip_entries_cannot_escape_the_install_folder()
    {
        string outside = Path.Combine(_root, "evil.txt");
        Assert.Throws<InstallException>(() => Installer.ExtractSafely(Payload(("../evil.txt", "x")), Path.Combine(_root, "target")));
        Assert.False(File.Exists(outside));
    }

    [Fact]
    public void Refuses_to_install_while_relay_cannot_be_closed()
    {
        _system.CanClose = false;
        var installer = new Installer(Layout, _system);
        InstallException e = Assert.Throws<InstallException>(() => installer.Install(Payload(("Relay.exe", "v1")), "0.1.0", null, new InstallOptions(true)));
        Assert.Contains("still running", e.Message);
        Assert.False(File.Exists(Layout.AppExe));
    }

    [Fact]
    public void Uninstall_keeps_user_data_unless_asked()
    {
        var installer = new Installer(Layout, _system);
        installer.Install(Payload(("Relay.exe", "v1")), "0.1.0", null, new InstallOptions(true));
        Directory.CreateDirectory(Layout.UserDataDir);

        UninstallResult kept = installer.Uninstall(deleteUserData: false);

        Assert.False(File.Exists(Layout.AppExe));
        Assert.True(Directory.Exists(Layout.UserDataDir));
        Assert.Null(_system.Shortcut);
        Assert.Null(_system.Entry);
        Assert.Null(_system.StartCommand);
        Assert.Equal(0, kept.KeysDeleted);
        Assert.Equal(0, _system.KeyDeletes);

        installer.Install(Payload(("Relay.exe", "v1")), "0.1.0", null, new InstallOptions(true));
        UninstallResult deleted = installer.Uninstall(deleteUserData: true);
        Assert.False(Directory.Exists(Layout.UserDataDir));
        Assert.Equal(3, deleted.KeysDeleted);
        Assert.False(Directory.Exists(Layout.Root));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private sealed class RecordingSystem : ISystemIntegration
    {
        public bool CanClose { get; set; } = true;
        public string? Shortcut { get; private set; }
        public string? StartCommand { get; private set; }
        public UninstallEntry? Entry { get; private set; }
        public int KeyDeletes { get; private set; }

        public bool CloseRunningRelay(string appDir, TimeSpan wait) => CanClose;
        public void CreateShortcut(string shortcutPath, string target, string arguments, string description) => Shortcut = shortcutPath;
        public void DeleteShortcut(string shortcutPath) => Shortcut = null;
        public void SetStartAtSignIn(string? command) => StartCommand = command;
        public void RegisterUninstall(UninstallEntry entry) => Entry = entry;
        public void UnregisterUninstall() => Entry = null;
        public int DeleteSavedKeys()
        {
            KeyDeletes++;
            return 3;
        }
    }
}
