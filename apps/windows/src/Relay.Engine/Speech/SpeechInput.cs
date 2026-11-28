using System.Globalization;
using System.Speech.Recognition;
using System.Threading.Channels;

namespace Relay.Engine.Speech;

/// <summary>A finalized utterance from the recognizer.</summary>
/// <param name="Text">What the Windows recognizer heard (empty when it could not tell).</param>
/// <param name="Confidence">Recognizer confidence, 0–1.</param>
/// <param name="Audio">The utterance as WAV, only when <see cref="SpeechInput.CaptureAudio"/> is on.</param>
public sealed record HeardUtterance(string Text, float Confidence, byte[]? Audio = null);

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

    /// <summary>Shortest audio worth sending to a cloud transcriber (shorter is a click or a breath).</summary>
    private static readonly TimeSpan MinUtterance = TimeSpan.FromMilliseconds(400);

    /// <summary>
    /// On when a cloud transcriber is chosen: the recognizer then only finds where each utterance
    /// starts and ends, and the audio of every utterance (recognized or not) is handed over.
    /// </summary>
    public bool CaptureAudio { get; set; }

    public SpeechInput(IEnumerable<string> appNames, CultureInfo? culture = null)
        : this(appNames, e => e.SetInputToDefaultAudioDevice(), culture)
    {
    }

    /// <summary>Tests feed recorded audio instead of the microphone.</summary>
    internal SpeechInput(IEnumerable<string> appNames, Action<SpeechRecognitionEngine> setInput, CultureInfo? culture = null)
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
        setInput(_engine);
        _engine.SpeechDetected += (_, _) => SpeechStarted?.Invoke();
        // Real microphone level (0–100 from the recognizer), for level meters. Never synthesized.
        _engine.AudioLevelUpdated += (_, e) => { if (!_muted) AudioLevel?.Invoke(e.AudioLevel / 100f); };
        _engine.SpeechRecognized += OnRecognized;
        _engine.SpeechRecognitionRejected += (_, e) =>
        {
            if (CaptureAudio && Capture(e.Result) is { } wav)
            {
                _heard.Writer.TryWrite(new HeardUtterance(string.Empty, 0f, wav));
                return;
            }
            Unclear?.Invoke();
        };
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
        byte[]? wav = CaptureAudio ? Capture(e.Result) : null;
        _heard.Writer.TryWrite(new HeardUtterance(e.Result.Text, e.Result.Confidence, wav));
    }

    private byte[]? Capture(RecognitionResult? result)
    {
        if (_muted || DateTime.UtcNow < _ignoreUntil || result?.Audio is not { } audio || audio.Duration < MinUtterance)
        {
            return null;
        }
        using var ms = new MemoryStream();
        audio.WriteToWaveStream(ms);
        return ms.ToArray();
    }

    public void Dispose()
    {
        Stop();
        _engine.Dispose();
    }
}
