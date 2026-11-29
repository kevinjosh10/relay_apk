using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Relay.Engine.Hosting;
using Relay.Engine.Screen;
using Relay.Engine.Speech;

namespace Relay.Desktop.Workspace;

/// <summary>
/// API setup section "Mode and narration" (PRODUCT_SPEC Addendum E): the mode, how much Relay says about
/// windows, speech speed and voice, text size, and whether NVDA or Narrator speaks for Relay. Every
/// control saves at once; switching mode keeps History, keys and providers.
/// </summary>
internal sealed class ExperienceSetup
{
    private readonly RelayHost _host;
    private readonly FrameworkElement _owner;
    private readonly StackPanel _panel;

    public ExperienceSetup(RelayHost host, StackPanel container, FrameworkElement owner)
    {
        _host = host;
        _owner = owner;
        _panel = container;
        host.Experience.Changed += _ => owner.Dispatcher.BeginInvoke(Build);
        Build();
    }

    private void Build()
    {
        Experience x = _host.Experience.Current;
        _panel.Children.Clear();
        Chips("MODE", [("accessibility", "Accessibility Mode"), ("normal", "Normal Mode")], x.Mode ?? string.Empty,
            v => _host.Experience.Update(x with { Mode = v }));
        Chips("HOW MUCH RELAY SAYS ABOUT WINDOWS", Enum.GetValues<Narration>().Select(n => (n.ToString(), n == Narration.Complete ? "Everything" : n.ToString())).ToList(),
            x.Narration.ToString(), v => _host.Experience.Update(x with { Narration = Enum.Parse<Narration>(v) }));
        Chips("SPEAKING SPEED", [("0.75", "Slow"), ("1", "Normal"), ("1.25", "Fast"), ("1.5", "Faster"), ("2", "Fastest")],
            x.Rate.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            v => _host.Experience.Update(x with { Rate = float.Parse(v, System.Globalization.CultureInfo.InvariantCulture) }));
        using (var voice = new SpeechOutput())
        {
            var voices = voice.Voices.Select(v => (v, v.Replace("Microsoft ", string.Empty).Replace(" Desktop", string.Empty))).ToList();
            voices.Insert(0, (string.Empty, "Default voice"));
            Chips("VOICE", voices, x.Voice ?? string.Empty, v => _host.Experience.Update(x with { Voice = v.Length == 0 ? null : v }));
        }
        Chips("TEXT SIZE IN RELAY", [("1", "100%"), ("1.25", "125%"), ("1.5", "150%"), ("2", "200%")],
            x.TextScale.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            v => _host.Experience.Update(x with { TextScale = double.Parse(v, System.Globalization.CultureInfo.InvariantCulture) }));
        Check("Let NVDA or Narrator speak for Relay when it's running (its voice, speed and braille)", x.ScreenReaderSpeaks,
            v => _host.Experience.Update(x with { ScreenReaderSpeaks = v }));
        Check("Allow sending what's in the window in front to the reasoning provider (password fields are never sent)", x.ShareScreen,
            v => _host.Experience.Update(x with { ShareScreen = v }));
    }

    private void Chips(string label, IReadOnlyList<(string Value, string Name)> options, string current, Action<string> pick)
    {
        _panel.Children.Add(new TextBlock { Text = label, Style = (Style)_owner.FindResource("Label"), Margin = new Thickness(0, 12, 0, 8) });
        var wrap = new WrapPanel();
        AutomationProperties.SetName(wrap, label.ToLowerInvariant());
        foreach ((string value, string name) in options)
        {
            var chip = new RadioButton { Content = name, Style = (Style)_owner.FindResource("Chip"), GroupName = label, IsChecked = value == current };
            chip.Checked += (_, _) => { if (value != current) pick(value); };
            wrap.Children.Add(chip);
        }
        _panel.Children.Add(wrap);
    }

    private void Check(string text, bool on, Action<bool> set)
    {
        var box = new CheckBox { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, IsChecked = on, Margin = new Thickness(0, 14, 0, 0),
            Foreground = (System.Windows.Media.Brush)_owner.FindResource("Ink") };
        box.Checked += (_, _) => set(true);
        box.Unchecked += (_, _) => set(false);
        _panel.Children.Add(box);
    }
}
