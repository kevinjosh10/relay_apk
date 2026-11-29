using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Relay.Desktop.Interop;
using Relay.Engine.Data;
using Relay.Engine.Hosting;
using Relay.Engine.Providers;
using Relay.Engine.Speech;

namespace Relay.Desktop.Workspace;

/// <summary>
/// The full workspace: History (what Relay did, newest brightest) and API setup. Every control is
/// wired to the engine; nothing here is decorative.
/// </summary>
public partial class WorkspaceWindow : Window
{
    private readonly RelayHost _host;
    private string? _providerId;
    private readonly SpeechSetup _sttSetup;
    private readonly SpeechSetup _ttsSetup;

    /// <summary>Closing the window keeps Relay running in the tray; Quit from the tray exits.</summary>
    public bool AllowClose { get; set; }

    public WorkspaceWindow(RelayHost host)
    {
        InitializeComponent();
        _host = host;
        Wordmark.Data = WindowInterop.LoadOutline("relay-wordmark.pathdata.txt", nonZero: true);
        SourceInitialized += (_, _) => WindowInterop.UseDarkTitleBar(this);
        CommandBox.TextChanged += (_, _) => CommandHint.Visibility = CommandBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

        host.ListeningChanged += _ => Ui(RefreshFacts);
        host.StepRecorded += _ => Ui(RefreshHistory);

        BuildProviderChips();
        _sttSetup = new SpeechSetup(host, SpeechKind.Stt, SttControls, SttStatus, this);
        _ttsSetup = new SpeechSetup(host, SpeechKind.Tts, TtsControls, TtsStatus, this);
        _sttSetup.Changed += RefreshFacts;
        _ = new ExperienceSetup(host, ExperienceControls, this);
        // Text size in Relay's own window (Mode and narration setting).
        ApplyScale(host.Experience.Current.TextScale);
        host.Experience.Changed += x => Dispatcher.BeginInvoke(() => ApplyScale(x.TextScale));
        _ttsSetup.Changed += RefreshFacts;
        RefreshFacts();
        RefreshHistory();
        RefreshApi();
    }

    private void Ui(Action a) => Dispatcher.BeginInvoke(a, DispatcherPriority.Background);

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }

    // ---------------------------------------------------------------- rail

    private void RefreshFacts()
    {
        Count.Text = _host.History.CompletedCount().ToString(System.Globalization.CultureInfo.InvariantCulture);
        FactListening.Text = _host.IsListening ? "ON" : "OFF";
        FactShortcut.Text = _host.HotkeyAvailable ? "CTRL + ALT + SPACE" : "TAKEN BY ANOTHER APP";
        SpeechSettings sp = _host.Speech.Settings;
        FactSpeech.Text = _host.Speech.IsCloud(SpeechKind.Stt)
            ? $"{SpeechService.Find(sp.SttProvider)?.Name.ToUpperInvariant()} · CLOUD"
            : SpeechInput.InstalledRecognizers().Count > 0 ? "WINDOWS · OFFLINE" : "NOT INSTALLED";
        FactQuestions.Text = _host.Reasoning.IsConfigured(out _)
            ? (ReasoningService.Find(_host.Reasoning.Settings.ProviderId)?.Name ?? "SET").ToUpperInvariant()
            : "NOT SET UP";
        ListenButton.Content = _host.IsListening ? "Stop listening" : "Start listening";
        AutomationProperties_SetHelp(ListenButton, "Same as pressing Control Alt Space");
    }

    private static void AutomationProperties_SetHelp(DependencyObject o, string help) =>
        System.Windows.Automation.AutomationProperties.SetHelpText(o, help);

    private void OnListenClick(object sender, RoutedEventArgs e) => _host.ToggleListening();

    // ---------------------------------------------------------------- history

    private void RefreshHistory()
    {
        IReadOnlyList<HistoryEntry> entries = _host.History.Recent(60);
        HistoryEmpty.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        HistoryScroll.Visibility = entries.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        HistoryList.Items.Clear();
        for (int i = 0; i < entries.Count; i++)
        {
            HistoryList.Items.Add(Row(entries[i], i));
        }
        Count.Text = _host.History.CompletedCount().ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>One history row. Newest is brightest; older rows step down the grey ramp (never below readable contrast).</summary>
    private FrameworkElement Row(HistoryEntry e, int index)
    {
        Brush ink = (Brush)FindResource(index == 0 ? "Ink" : index < 4 ? "InkSecondary" : "InkTertiary");
        (string glyph, string state) = e.Outcome switch
        {
            Outcome.Completed => ("✓", "done"),
            Outcome.Failed => ("!", "failed"),
            Outcome.Cancelled => ("−", "not done"),
            Outcome.Pending => ("◌", "waiting"),
            _ => ("◌", "not confirmed"),
        };
        Brush tone = (Brush)FindResource(e.Outcome switch
        {
            Outcome.Completed => "Success",
            Outcome.Failed => "Danger",
            Outcome.Pending or Outcome.Unverified => "Warning",
            _ => "InkTertiary",
        });
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var badge = new Grid { Width = 32, Height = 32, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) };
        badge.Children.Add(new Ellipse { Stroke = tone, StrokeThickness = 1.5 });
        badge.Children.Add(new TextBlock { Text = glyph, Foreground = tone, FontSize = 14, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });

        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = e.Description, FontSize = 22, Foreground = ink, TextTrimming = TextTrimming.CharacterEllipsis });
        text.Children.Add(new TextBlock
        {
            Text = $"{state.ToUpperInvariant()} · {e.Detail}".ToUpperInvariant(),
            Style = (Style)FindResource("Label"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 4, 0, 0),
        });
        Grid.SetColumn(text, 1);

        var time = new TextBlock { Text = e.At.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture), Style = (Style)FindResource("Label"), Margin = new Thickness(16, 6, 18, 0) };
        Grid.SetColumn(time, 2);

        grid.Children.Add(badge);
        grid.Children.Add(text);
        grid.Children.Add(time);

        var row = new Border
        {
            BorderBrush = (Brush)FindResource("Divider"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 14, 0, 14),
            Child = grid,
            Focusable = true,
        };
        System.Windows.Automation.AutomationProperties.SetName(row, $"{e.Description}, {state}, at {e.At:HH:mm}. {e.Detail}");
        return row;
    }

    private void ApplyScale(double scale)
    {
        if (Content is FrameworkElement root)
        {
            root.LayoutTransform = Math.Abs(scale - 1) < 0.01 ? Transform.Identity : new ScaleTransform(scale, scale);
        }
    }

    // ---------------------------------------------------------------- command box

    private void OnCommandKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && CommandBox.Text.Trim().Length > 0)
        {
            _host.Submit(CommandBox.Text);
            CommandBox.Clear();
            e.Handled = true;
        }
    }

    private void OnTab(object sender, RoutedEventArgs e)
    {
        if (HistoryPanel is null || ApiPanel is null)
        {
            return; // during InitializeComponent
        }
        bool history = TabHistory.IsChecked == true;
        HistoryPanel.Visibility = history ? Visibility.Visible : Visibility.Collapsed;
        ApiPanel.Visibility = history ? Visibility.Collapsed : Visibility.Visible;
        if (!history)
        {
            RefreshApi();
        }
    }

    // ---------------------------------------------------------------- API setup

    private void BuildProviderChips()
    {
        foreach (ProviderInfo p in ReasoningService.Catalog)
        {
            var chip = new RadioButton { Content = p.Name, Style = (Style)FindResource("Chip"), GroupName = "Provider", Tag = p.Id };
            chip.Checked += (_, _) => SelectProvider(p.Id);
            ProviderChips.Children.Add(chip);
        }
    }

    private void RefreshApi()
    {
        SttStatus.Text = SpeechInput.InstalledRecognizers() is { Count: > 0 } r
            ? $"WINDOWS SPEECH · {string.Join(", ", r).ToUpperInvariant()} · WORKS OFFLINE"
            : "NO WINDOWS SPEECH RECOGNIZER INSTALLED";
        using (var voice = new SpeechOutput())
        {
            TtsStatus.Text = $"WINDOWS VOICES · {voice.Voices.Count} INSTALLED · WORKS OFFLINE";
        }
        _sttSetup.Refresh(); // a cloud choice replaces the Windows status line
        _ttsSetup.Refresh();
        ReasoningSettings s = _host.Reasoning.Settings;
        ReasoningStatus.Text = _host.Reasoning.IsConfigured(out string why)
            ? $"READY · {ReasoningService.Find(s.ProviderId)?.Name.ToUpperInvariant()} · {s.Model?.ToUpperInvariant()}"
            : why.ToUpperInvariant();
        AllowCloud.IsChecked = s.AllowCloud;
        string? selected = _providerId ?? s.ProviderId;
        foreach (RadioButton chip in ProviderChips.Children.OfType<RadioButton>())
        {
            chip.IsChecked = (string)chip.Tag == selected;
        }
        if (selected is not null)
        {
            ShowProvider(selected);
        }
        RefreshFacts();
    }

    private void SelectProvider(string id)
    {
        _providerId = id;
        TestResult.Text = string.Empty;
        ModelRow.Visibility = Visibility.Collapsed;
        ShowProvider(id);
    }

    private void ShowProvider(string id)
    {
        ProviderInfo? p = ReasoningService.Find(id);
        if (p is null)
        {
            return;
        }
        CustomUrlRow.Visibility = id == "custom" ? Visibility.Visible : Visibility.Collapsed;
        if (id == "custom" && CustomUrl.Text.Length == 0)
        {
            CustomUrl.Text = _host.Reasoning.Settings.CustomBaseUrl ?? string.Empty;
        }
        KeyRow.Visibility = p.NeedsKey ? Visibility.Visible : Visibility.Collapsed;
        string? key = p.NeedsKey ? CredentialStore.Read(p.Id) : null;
        KeyLabel.Text = $"{p.Name.ToUpperInvariant()} API KEY";
        KeyState.Text = key is null ? "NOT SAVED" : $"SAVED IN WINDOWS CREDENTIAL MANAGER · {CredentialStore.Mask(key)}";
        RemoveKeyButton.IsEnabled = key is not null;
    }

    private void OnSaveKey(object sender, RoutedEventArgs e)
    {
        if (_providerId is null || KeyBox.Password.Trim().Length == 0)
        {
            KeyState.Text = "PASTE A KEY FIRST";
            return;
        }
        CredentialStore.Save(_providerId, KeyBox.Password.Trim());
        KeyBox.Clear();
        ShowProvider(_providerId);
        RefreshApi();
    }

    private void OnRemoveKey(object sender, RoutedEventArgs e)
    {
        if (_providerId is not null)
        {
            CredentialStore.Delete(_providerId);
            ShowProvider(_providerId);
            RefreshApi();
        }
    }

    private void OnCloudChanged(object sender, RoutedEventArgs e)
    {
        bool allow = AllowCloud.IsChecked == true;
        if (allow != _host.Reasoning.Settings.AllowCloud)
        {
            _host.Reasoning.Save(_host.Reasoning.Settings with { AllowCloud = allow }); // also gates cloud speech
            RefreshApi();
        }
    }

    private async void OnTest(object sender, RoutedEventArgs e)
    {
        if (_providerId is null)
        {
            TestResult.Text = "Choose a provider first.";
            return;
        }
        TestButton.IsEnabled = false;
        TestResult.Text = "Testing…";
        string? url = _providerId == "custom" ? CustomUrl.Text.Trim() : null;
        ProviderResult r = await _host.Reasoning.TestAsync(_providerId, url, CancellationToken.None);
        TestButton.IsEnabled = true;
        TestResult.Text = r.Message;
        ModelChips.Children.Clear();
        ModelRow.Visibility = r.Ok && r.Models.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        string providerId = _providerId;
        foreach (string model in r.Models)
        {
            var chip = new RadioButton { Content = model, Style = (Style)FindResource("Chip"), GroupName = "Model", FontSize = 13 };
            chip.IsChecked = _host.Reasoning.Settings.ProviderId == providerId && _host.Reasoning.Settings.Model == model;
            chip.Checked += (_, _) =>
            {
                _host.Reasoning.Save(_host.Reasoning.Settings with { ProviderId = providerId, Model = model, CustomBaseUrl = url ?? _host.Reasoning.Settings.CustomBaseUrl });
                RefreshApi();
            };
            ModelChips.Children.Add(chip);
        }
    }
}
