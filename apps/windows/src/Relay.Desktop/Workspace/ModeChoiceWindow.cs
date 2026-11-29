using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Relay.Engine.Hosting;
using Relay.Engine.Platform;

namespace Relay.Desktop.Workspace;

/// <summary>
/// First run: choose Accessibility Mode or Normal Mode. Fully keyboard and screen-reader operable
/// (focus starts on Accessibility Mode; Tab moves; Enter chooses); spoken aloud when no screen reader
/// is running. The choice can be changed any time by voice ("switch to normal mode") or in API setup.
/// </summary>
internal sealed class ModeChoiceWindow : Window
{
    public ModeChoiceWindow(RelayHost host)
    {
        Title = "Welcome to Relay";
        Width = 640;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.NoResize;
        Background = (Brush)Application.Current.FindResource("Ground");
        var stack = new StackPanel { Margin = new Thickness(36) };
        stack.Children.Add(new TextBlock { Text = "How would you like to use Relay?", FontSize = 30, Foreground = (Brush)Application.Current.FindResource("Ink"), Margin = new Thickness(0, 0, 0, 20) });
        Button a = Choice("Accessibility Mode",
            "Made to be used without seeing the screen. Relay tells you what changed after every step, reads windows by importance, lets you explore item by item and confirms everything by voice. Works with NVDA and Narrator.",
            () => Pick(host, "accessibility"));
        Button n = Choice("Normal Mode", "Talk or type. Relay works quietly with visual progress, outlines what it clicks and shows results in the notch.",
            () => Pick(host, "normal"));
        stack.Children.Add(a);
        stack.Children.Add(n);
        Content = stack;
        Loaded += (_, _) =>
        {
            a.Focus();
            if (!NativeScreenReader.IsRunning())
            {
                using var voice = new Relay.Engine.Speech.SpeechOutput();
                _ = voice.SpeakAsync("Welcome to Relay. Press Enter for Accessibility Mode, made to be used without seeing the screen. Or press Tab, then Enter, for Normal Mode. You can switch any time by saying switch mode.");
            }
        };
    }

    private Button Choice(string title, string body, Action onClick)
    {
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = title, FontSize = 22, Foreground = (Brush)Application.Current.FindResource("Ink") });
        text.Children.Add(new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)Application.Current.FindResource("InkSecondary"), Margin = new Thickness(0, 6, 0, 0) });
        var b = new Button { Content = text, Margin = new Thickness(0, 0, 0, 14), Padding = new Thickness(22, 18, 22, 18), HorizontalContentAlignment = HorizontalAlignment.Left,
            Style = (Style)Application.Current.FindResource("Pill") };
        AutomationProperties.SetName(b, $"{title}. {body}");
        b.Click += (_, _) => onClick();
        return b;
    }

    private void Pick(RelayHost host, string mode)
    {
        host.Experience.Update(host.Experience.Current with { Mode = mode });
        DialogResult = true;
    }
}
