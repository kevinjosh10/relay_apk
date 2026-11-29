using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Relay.Engine.Data;
using Relay.Engine.Hosting;
using Relay.Engine.Speech;

namespace Relay.Desktop.Workspace;

/// <summary>
/// API setup rows for speech to text and the voice: provider chips, optional model / voice /
/// language / address, and a real round-trip test. Every control saves to the engine at once.
/// Keys are shared with "Answering questions" (one OpenAI or Sarvam key covers both).
/// </summary>
internal sealed class SpeechSetup
{
    private readonly RelayHost _host;
    private readonly SpeechKind _kind;
    private readonly FrameworkElement _owner;
    private readonly TextBlock _status;
    private readonly StackPanel _fields = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBox _model = new();
    private readonly TextBox _voice = new();
    private readonly TextBox _language = new();
    private readonly TextBox _address = new();
    private readonly StackPanel _voiceRow;
    private readonly StackPanel _addressRow;
    private readonly StackPanel _keyRow = new() { Margin = new Thickness(0, 0, 0, 12) };
    private readonly PasswordBox _key = new();
    private readonly TextBlock _keyState = new();
    private TextBlock _keyLabel = new();
    private string? _keyProvider;
    private readonly TextBlock _privacy;
    private readonly TextBlock _result;
    private readonly Button _test;
    private readonly WrapPanel _chips = new() { Margin = new Thickness(0, 0, 0, 12) };

    /// <summary>A speech choice was saved (the window refreshes its summary).</summary>
    public event Action? Changed;

    public SpeechSetup(RelayHost host, SpeechKind kind, StackPanel container, TextBlock status, FrameworkElement owner)
    {
        _host = host;
        _kind = kind;
        _owner = owner;
        _status = status;
        string what = kind == SpeechKind.Stt ? "Speech to text" : "Voice";

        container.Children.Add(Label("PROVIDER", new Thickness(0, 0, 0, 8)));
        AutomationProperties.SetName(_chips, $"{what} provider");
        foreach (SpeechProviderInfo p in SpeechService.Catalog)
        {
            var chip = new RadioButton { Content = p.Name, Style = (Style)owner.FindResource("Chip"), GroupName = $"Speech{kind}", Tag = p.Id };
            chip.Checked += (_, _) => Choose(p.Id);
            _chips.Children.Add(chip);
        }
        container.Children.Add(_chips);

        _fields.Children.Add(Field("MODEL", _model, $"{what} model id"));
        _voiceRow = Field("VOICE", _voice, "Voice name");
        _fields.Children.Add(_voiceRow);
        _fields.Children.Add(Field(kind == SpeechKind.Stt ? "LANGUAGE · EMPTY = DETECT" : "LANGUAGE", _language, "Language code, for example en-IN"));
        _addressRow = Field("ADDRESS", _address, "Custom speech provider address, starting with https");
        _fields.Children.Add(_addressRow);
        BuildKeyRow(owner, what);
        _fields.Children.Add(_keyRow);
        foreach (TextBox box in new[] { _model, _voice, _language, _address })
        {
            box.LostFocus += (_, _) => SaveFields();
        }
        _privacy = new TextBlock { Style = (Style)owner.FindResource("Label"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
        _fields.Children.Add(_privacy);
        _test = new Button { Content = kind == SpeechKind.Stt ? "Test speech to text" : "Test voice", Style = (Style)owner.FindResource("FilledPill"), HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetAutomationId(_test, $"Test{kind}");
        _test.Click += OnTest;
        _fields.Children.Add(_test);
        _result = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = (System.Windows.Media.Brush)owner.FindResource("InkSecondary"), Margin = new Thickness(0, 10, 0, 0) };
        AutomationProperties.SetLiveSetting(_result, AutomationLiveSetting.Polite);
        AutomationProperties.SetAutomationId(_result, $"{kind}Result");
        _fields.Children.Add(_result);
        container.Children.Add(_fields);
    }

    public void Refresh()
    {
        SpeechSettings s = _host.Speech.Settings;
        string id = _kind == SpeechKind.Stt ? s.SttProvider : s.TtsProvider;
        SpeechProviderInfo p = SpeechService.Find(id) ?? SpeechService.Catalog[0];
        foreach (RadioButton chip in _chips.Children.OfType<RadioButton>())
        {
            chip.IsChecked = (string)chip.Tag == p.Id;
        }
        bool cloud = p.Protocol != SpeechProtocol.Windows;
        _fields.Visibility = cloud ? Visibility.Visible : Visibility.Collapsed;
        _model.Text = (_kind == SpeechKind.Stt ? s.SttModel : s.TtsModel) ?? string.Empty;
        _voice.Text = s.TtsVoice ?? string.Empty;
        _language.Text = (_kind == SpeechKind.Stt ? s.SttLanguage : s.TtsLanguage) ?? string.Empty;
        _address.Text = (p.Id == "freellmapi" ? _host.Reasoning.Settings.FreeUrl : s.CustomBaseUrl) ?? string.Empty;
        _voiceRow.Visibility = _kind == SpeechKind.Tts ? Visibility.Visible : Visibility.Collapsed;
        _addressRow.Visibility = p.Id is "custom" or "freellmapi" ? Visibility.Visible : Visibility.Collapsed;
        // Every cloud provider gets its key field right here (one Sarvam or OpenAI key covers voice,
        // speech to text and questions); it is saved under that provider's own Credential Manager entry.
        _keyRow.Visibility = cloud ? Visibility.Visible : Visibility.Collapsed;
        _keyLabel.Text = $"{p.Name.ToUpperInvariant()} KEY";
        _keyProvider = p.KeyId;
        _keyState.Text = CredentialStore.Read(p.KeyId) is { } saved ? $"SAVED · {CredentialStore.Mask(saved)}" : "NOT SAVED";
        SetHint(_model, $"Default: {(_kind == SpeechKind.Stt ? p.SttModel : p.TtsModel)}");
        SetHint(_voice, $"Default: {p.Voice}");
        _privacy.Text = _kind == SpeechKind.Stt
            ? $"WHILE RELAY IS LISTENING, EACH THING YOU SAY IS SENT TO {p.Name.ToUpperInvariant()} TO BE WRITTEN DOWN"
            : $"EVERYTHING RELAY SAYS IS SENT TO {p.Name.ToUpperInvariant()} TO BE SPOKEN · WINDOWS VOICE IF IT FAILS";

        if (!cloud)
        {
            return; // the Windows status line set by the window stays
        }
        string key = CredentialStore.Read(p.KeyId) is { } k ? $"KEY SAVED · {CredentialStore.Mask(k)}" : "ADD THE KEY BELOW";
        _status.Text = _host.Speech.IsReady(_kind, out string why)
            ? $"READY · {p.Name.ToUpperInvariant()} · {key}"
            : $"{why.ToUpperInvariant()} · {key}";
    }

    private void Choose(string providerId)
    {
        SpeechSettings s = _host.Speech.Settings;
        string current = _kind == SpeechKind.Stt ? s.SttProvider : s.TtsProvider;
        if (current == providerId)
        {
            return;
        }
        // Model and voice ids belong to a provider, so they reset when the provider changes.
        _host.SaveSpeech(_kind == SpeechKind.Stt
            ? s with { SttProvider = providerId, SttModel = null }
            : s with { TtsProvider = providerId, TtsModel = null, TtsVoice = null });
        _result.Text = string.Empty;
        Refresh();
        Changed?.Invoke();
    }

    private void SaveFields()
    {
        static string? Clean(TextBox b) => b.Text.Trim() is { Length: > 0 } t ? t : null;
        SpeechSettings s = _host.Speech.Settings;
        SpeechSettings next = _kind == SpeechKind.Stt
            ? s with { SttModel = Clean(_model), SttLanguage = Clean(_language), CustomBaseUrl = Clean(_address) ?? s.CustomBaseUrl }
            : s with { TtsModel = Clean(_model), TtsVoice = Clean(_voice), TtsLanguage = Clean(_language), CustomBaseUrl = Clean(_address) ?? s.CustomBaseUrl };
        string? id = _kind == SpeechKind.Stt ? s.SttProvider : s.TtsProvider;
        if (id == "freellmapi")
        {
            // FreeLLMAPI's address is shared with its reasoning slot (one address for its one key).
            next = next with { CustomBaseUrl = s.CustomBaseUrl };
            if (Clean(_address) is { } free && free != _host.Reasoning.Settings.FreeUrl)
            {
                _host.Reasoning.Save(_host.Reasoning.Settings with { FreeUrl = free });
                Refresh();
                Changed?.Invoke();
            }
        }
        if (next != s)
        {
            _host.SaveSpeech(next);
            Refresh();
            Changed?.Invoke();
        }
    }

    private async void OnTest(object sender, RoutedEventArgs e)
    {
        SaveFields();
        _test.IsEnabled = false;
        _result.Text = "Testing…";
        SpeechResult r = await _host.Speech.TestAsync(_kind, CancellationToken.None);
        _result.Text = r.Message;
        if (r.Ok && r.Audio is { } clips)
        {
            using var output = new SpeechOutput();
            await output.PlayAsync(clips);
        }
        _test.IsEnabled = true;
        Refresh();
    }

    /// <summary>Key for the custom speech address only (Credential Manager "Relay/provider/custom-speech").</summary>
    private void BuildKeyRow(FrameworkElement owner, string what)
    {
        _keyLabel = Label("KEY", new Thickness(0, 0, 0, 8));
        _keyRow.Children.Add(_keyLabel);
        AutomationProperties.SetName(_key, $"{what} key for the custom address");
        var save = new Button { Content = "Save key", Style = (Style)owner.FindResource("Pill"), Margin = new Thickness(8, 0, 0, 0) };
        save.Click += (_, _) =>
        {
            if (_key.Password.Trim().Length == 0)
            {
                _keyState.Text = "PASTE A KEY FIRST";
                return;
            }
            if (_keyProvider is null)
            {
                return;
            }
            CredentialStore.Save(_keyProvider, _key.Password.Trim());
            _key.Clear();
            Refresh();
            Changed?.Invoke();
        };
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(_key);
        Grid.SetColumn(save, 1);
        row.Children.Add(save);
        _keyRow.Children.Add(row);
        _keyState.Style = (Style)owner.FindResource("Label");
        _keyState.Margin = new Thickness(0, 8, 0, 0);
        _keyRow.Children.Add(_keyState);
    }

    private StackPanel Field(string label, TextBox box, string name)
    {
        AutomationProperties.SetName(box, name);
        var row = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        row.Children.Add(Label(label, new Thickness(0, 0, 0, 8)));
        var hint = new TextBlock { IsHitTestVisible = false, Foreground = (System.Windows.Media.Brush)_owner.FindResource("InkTertiary"), Margin = new Thickness(13, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var grid = new Grid();
        grid.Children.Add(box);
        grid.Children.Add(hint);
        box.Tag = hint;
        box.TextChanged += (_, _) => hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        row.Children.Add(grid);
        return row;
    }

    private static void SetHint(TextBox box, string text)
    {
        if (box.Tag is TextBlock hint)
        {
            hint.Text = text;
            hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetHelpText(box, text);
        }
    }

    private TextBlock Label(string text, Thickness margin) =>
        new() { Text = text, Style = (Style)_owner.FindResource("Label"), Margin = margin };
}
