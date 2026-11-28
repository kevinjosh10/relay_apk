using System.Globalization;
using System.Speech.Recognition;
using System.Threading.Channels;

namespace Relay.Engine.Speech;

/// <summary>A finalized utterance from the recognizer.</summary>
/// <param name="Text">What was heard.</param>
/// <param name="Confidence">Recognizer confidence, 0–1.</param>
public sealed record HeardUtterance(string Text, float Confidence);

/// <summary>
/// Offline speech recognition through the Windows desktop recognizer (SAPI, en-US on this
/// machine). A dictation grammar handles free speech; a command grammar built from the real
/// installed-app names makes "open Spotify" far more reliable than dictation alone.
/// Results heard while Relay itself is speaking are dropped so Relay never hears itself.
/// </summary>
public sealed class SpeechInput : IDisposable
{
    private readonly SpeechRecognitionEngine _engine;
    private readonly Channel<HeardUtterance> _heard = Channel.CreateBounded<HeardUtterance>(
        new BoundedChannelOptions(8) { FullMode = BoundedChannelFullMode.DropOldest });
    private volatile bool _muted;
    private DateTime _ignoreUntil = DateTime.MinValue;
    private bool _running;

    public SpeechInput(IEnumerable<string> appNames, CultureInfo? culture = null)
    {
        _engine = new SpeechRecognitionEngine(culture ?? new CultureInfo("en-US"));
        _engine.LoadGrammar(new DictationGrammar { Name = "dictation" });
        string[] names = appNames.Where(n => n.Length is > 1 and < 48).Distinct(StringComparer.OrdinalIgnoreCase).Take(400).ToArray();
        if (names.Length > 0)
        {
            var command = new GrammarBuilder(new Choices("open", "launch", "start", "switch to", "go to", "close", "quit"));
            command.Append(new Choices(names));
            _engine.LoadGrammar(new Grammar(command) { Name = "apps", Priority = 1 });
        }
        _engine.SetInputToDefaultAudioDevice();
        _engine.SpeechDetected += (_, _) => SpeechStarted?.Invoke();
        // Real microphone level (0–100 from the recognizer), for level meters. Never synthesized.
        _engine.AudioLevelUpdated += (_, e) => { if (!_muted) AudioLevel?.Invoke(e.AudioLevel / 100f); };
        _engine.SpeechRecognized += OnRecognized;
        _engine.SpeechRecognitionRejected += (_, _) => Unclear?.Invoke();
    }

    /// <summary>The user started talking (for barge-in and the "listening" indicator).</summary>
    public event Action? SpeechStarted;

    /// <summary>Microphone input level, 0–1, while listening.</summary>
    public event Action<float>? AudioLevel;

    /// <summary>Speech was heard but nothing could be recognized.</summary>
    public event Action? Unclear;

    public ChannelReader<HeardUtterance> Heard => _heard.Reader;

    public static IReadOnlyList<string> InstalledRecognizers() =>
        SpeechRecognitionEngine.InstalledRecognizers().Select(r => $"{r.Culture.Name} ({r.Id})").ToList();

    public void Start()
    {
        if (!_running)
        {
            _engine.RecognizeAsync(RecognizeMode.Multiple);
            _running = true;
        }
        _muted = false;
    }

    /// <summary>Stop acting on speech (always-on toggled off). The microphone is released.</summary>
    public void Stop()
    {
        _muted = true;
        if (_running)
        {
            _engine.RecognizeAsyncCancel();
            _running = false;
        }
    }

    /// <summary>Ignore anything heard until Relay has finished speaking (plus a short tail).</summary>
    public void SuppressWhile(Task speaking)
    {
        _ignoreUntil = DateTime.MaxValue;
        speaking.ContinueWith(_ => _ignoreUntil = DateTime.UtcNow.AddMilliseconds(350), TaskScheduler.Default);
    }

    private void OnRecognized(object? sender, SpeechRecognizedEventArgs e)
    {
        if (_muted || DateTime.UtcNow < _ignoreUntil || string.IsNullOrWhiteSpace(e.Result.Text))
        {
            return;
        }
        _heard.Writer.TryWrite(new HeardUtterance(e.Result.Text, e.Result.Confidence));
    }

    public void Dispose()
    {
        Stop();
        _engine.Dispose();
    }
}
