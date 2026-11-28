using System.Diagnostics;
using System.Windows;

namespace Relay.Setup;

public enum SetupMode { Install, Uninstall }

/// <summary>One window for installing, updating and removing Relay. Every state is announced to screen readers.</summary>
public partial class SetupWindow : Window
{
    private readonly Installer _installer;
    private readonly SetupMode _mode;
    private bool _finished;

    public SetupWindow(Installer installer, SetupMode mode)
    {
        InitializeComponent();
        _installer = installer;
        _mode = mode;
        if (mode == SetupMode.Uninstall)
        {
            Heading.Text = "Remove Relay";
            Body.Text = "Relay will be removed from this computer. Your history, settings and saved API keys stay unless you choose to delete them.";
            StartAtSignIn.Visibility = Visibility.Collapsed;
            DeleteData.Visibility = Visibility.Visible;
            Primary.Content = "Remove";
            Secondary.Content = "Cancel";
        }
        else if (App.OpenPayload() is { } payload)
        {
            payload.Dispose();
            bool update = installer.IsInstalled;
            Heading.Text = update ? "Update Relay" : "Install Relay";
            Body.Text = update
                ? $"Relay {App.Version} will replace the version on this computer. Your history, settings and keys are kept."
                : $"Relay {App.Version} will be installed for you only, in your user folder. No administrator rights are needed. Press Ctrl + Alt + Space any time to talk to it.";
            Primary.Content = update ? "Update" : "Install";
            Secondary.Content = "Cancel";
        }
        else
        {
            // A development build of the installer without the app inside: say so, offer nothing that can't work.
            Heading.Text = "Nothing to install";
            Body.Text = "This copy of the installer was built without Relay inside it. Build it with packaging\\windows\\build-installer.ps1.";
            Options.Visibility = Visibility.Collapsed;
            Primary.Visibility = Visibility.Collapsed;
            Secondary.Content = "Close";
        }
        Loaded += (_, _) => (Primary.IsVisible ? Primary : Secondary).Focus();
    }

    private async void OnPrimary(object sender, RoutedEventArgs e)
    {
        if (_finished)
        {
            // "Open Relay" after installing.
            Process.Start(new ProcessStartInfo(_installer.Layout.AppExe) { UseShellExecute = true, WorkingDirectory = _installer.Layout.AppDir });
            Close();
            return;
        }
        Primary.IsEnabled = false;
        Secondary.IsEnabled = false;
        Options.IsEnabled = false;
        bool startAtSignIn = StartAtSignIn.IsChecked == true;
        bool deleteData = DeleteData.IsChecked == true;
        var installer = new Installer(_installer.Layout, new WindowsIntegration(), line => Dispatcher.Invoke(() => Status.Text = line));
        try
        {
            if (_mode == SetupMode.Uninstall)
            {
                UninstallResult r = await Task.Run(() => installer.Uninstall(deleteData));
                Heading.Text = "Relay is removed";
                Status.Text = r.UserDataDeleted
                    ? $"Your history and settings were deleted, and {r.KeysDeleted} saved API {(r.KeysDeleted == 1 ? "key was" : "keys were")} removed from Windows Credential Manager."
                    : "Your history, settings and saved API keys were kept.";
                Primary.Visibility = Visibility.Collapsed;
            }
            else
            {
                await Task.Run(() =>
                {
                    using Stream payload = App.OpenPayload()!;
                    installer.Install(payload, App.Version, Environment.ProcessPath, new InstallOptions(startAtSignIn));
                });
                Heading.Text = "Relay is installed";
                Status.Text = "Find it in the Start menu. Press Ctrl + Alt + Space to start listening, and again to stop.";
                Primary.Content = "Open Relay";
                Primary.IsEnabled = true;
                _finished = true;
            }
            Options.Visibility = Visibility.Collapsed;
            Body.Visibility = Visibility.Collapsed;
            Secondary.Content = "Close";
            Secondary.IsEnabled = true;
            (Primary.IsVisible ? Primary : Secondary).Focus();
        }
        catch (Exception ex) when (ex is InstallException or IOException or UnauthorizedAccessException)
        {
            Status.Text = ex is InstallException ? ex.Message : $"That didn't work: {ex.Message}";
            Primary.IsEnabled = true;
            Secondary.IsEnabled = true;
            Options.IsEnabled = true;
            Primary.Focus();
        }
    }

    private void OnSecondary(object sender, RoutedEventArgs e) => Close();
}
