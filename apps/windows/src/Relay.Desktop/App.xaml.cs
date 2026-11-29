using System.Windows;
using Relay.Desktop.Notch;
using Relay.Desktop.Workspace;
using Relay.Engine.Hosting;
using Forms = System.Windows.Forms;

namespace Relay.Desktop;

/// <summary>
/// Relay for Windows: the notch (always on top), the workspace window and the tray icon, all driving
/// one engine. Runs in the user session with normal rights; one instance at a time (the global
/// shortcut can only belong to one process).
/// </summary>
public partial class App : Application
{
    private Mutex? _single;
    private RelayHost? _host;
    private NotchWindow? _notch;
    private WorkspaceWindow? _workspace;
    private Forms.NotifyIcon? _tray;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _single = new Mutex(initiallyOwned: true, @"Local\Relay.Desktop.SingleInstance", out bool first);
        if (!first)
        {
            MessageBox.Show("Relay is already running. Look for it in the notification area.", "Relay");
            Shutdown();
            return;
        }

        _notch = new NotchWindow();
        _notch.Show(); // visible immediately ("Starting Relay…") while installed apps load

        try
        {
            _host = await RelayHost.StartAsync();
        }
        catch (Exception ex) when (ex is DllNotFoundException or InvalidOperationException)
        {
            MessageBox.Show($"Relay couldn't start: {ex.Message}", "Relay");
            Shutdown();
            return;
        }

        _notch.Bind(_host);
        // First run: choose Accessibility or Normal Mode (keyboard and screen-reader operable).
        if (_host.Experience.Current.Mode is null)
        {
            new ModeChoiceWindow(_host).ShowDialog();
        }
        _workspace = new WorkspaceWindow(_host);
        _host.ListeningChanged += _ => Dispatcher.BeginInvoke(UpdateTrayMenu);
        CreateTray();
        if (!e.Args.Contains("--background"))
        {
            _workspace.Show();
        }
    }

    private void CreateTray()
    {
        string icon = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "relay.ico");
        _tray = new Forms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(icon),
            Text = "Relay",
            Visible = true,
            ContextMenuStrip = new Forms.ContextMenuStrip(),
        };
        _tray.DoubleClick += (_, _) => ShowWorkspace();
        UpdateTrayMenu();
    }

    private void UpdateTrayMenu()
    {
        if (_tray?.ContextMenuStrip is not { } menu || _host is null)
        {
            return;
        }
        menu.Items.Clear();
        menu.Items.Add("Open Relay", null, (_, _) => ShowWorkspace());
        menu.Items.Add(_host.IsListening ? "Stop listening\tCtrl+Alt+Space" : "Start listening\tCtrl+Alt+Space", null, (_, _) => _host.ToggleListening());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Quit Relay", null, (_, _) => Quit());
    }

    private void ShowWorkspace()
    {
        if (_workspace is null)
        {
            return;
        }
        _workspace.Show();
        if (_workspace.WindowState == WindowState.Minimized)
        {
            _workspace.WindowState = WindowState.Normal;
        }
        _workspace.Activate();
    }

    private void Quit()
    {
        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Dispose();
        }
        if (_workspace is not null)
        {
            _workspace.AllowClose = true;
            _workspace.Close();
        }
        _notch?.Close();
        _host?.Dispose();
        _single?.ReleaseMutex();
        Shutdown();
    }
}
