using Relay.Engine.Core;
using Relay.Engine.Data;
using Relay.Engine.Execution;
using Relay.Engine.Platform;
using Relay.Engine.Providers;
using Relay.Engine.Screen;
using Relay.Engine.Speech;

namespace Relay.Engine.Hosting;

/// <summary>
/// The whole Windows engine behind one object, shared by the desktop app and the CLI:
/// hotkey, always-on listening, the conversation loop, questions that can be answered by voice
/// or by click, and events a UI can render. All events may fire on background threads.
/// </summary>
public sealed class RelayHost : IDisposable
{
    private readonly SpeechOutput _voice = new();
    private readonly Earcons _earcons = new();
    private readonly object _gate = new();
    private SpeechInput? _input;
    private GlobalHotkey? _hotkey;
    private CancellationTokenSource? _current;
    private TaskCompletionSource<string?>? _pendingAnswer;
    private CancellationTokenSource? _loopStop;
    private (string Text, float Confidence, bool FromVoice)? _queued;
    private bool _listening;

    public RelayCore Core { get; }
    public AppCatalog Apps { get; } = new();
    public HistoryStore History { get; }
    public ReasoningService Reasoning { get; }
    /// <summary>Speech to text and voice: Windows by default, OpenAI/Sarvam/custom when chosen.</summary>
    public SpeechService Speech { get; }
    public Assistant Assistant { get; }

    /// <summary>False when another app already owns Ctrl+Alt+Space.</summary>
    public bool HotkeyAvailable { get; private set; }
    public bool IsListening => _listening;
    public bool IsBusy => _current is not null;
    public string? PendingQuestion { get; private set; }

    public event Action<bool>? ListeningChanged;
    public event Action<VoiceSession>? StateChanged;
    /// <summary>Text the user said or typed.</summary>
    public event Action<string>? Heard;
    /// <summary>Text Relay said.</summary>
    public event Action<string>? Said;
    /// <summary>A yes/no question is waiting (text) or was resolved (null).</summary>
    public event Action<string?>? Asking;
    public event Action<StepReport>? StepRecorded;
    /// <summary>Short status lines for logs.</summary>
    public event Action<string>? Log;
    /// <summary>Real microphone level 0–1 while listening.</summary>
    public event Action<float>? AudioLevel;
    /// <summary>A step started: zero-based index, total, description.</summary>
    public event Action<int, int, string>? StepStarted;
    /// <summary>True when a request starts, false when it ends for any reason (done, stopped, failed).</summary>
    public event Action<bool>? BusyChanged;
    /// <summary>Something for a running screen reader (NVDA, Narrator) to say instead of Relay's own voice.</summary>
    public event Action<string>? Announce;
    /// <summary>Screen rectangle of the element about to be pressed (Normal Mode highlight).</summary>
    public event Action<(int Left, int Top, int Right, int Bottom)>? Highlight;

    /// <summary>The window in front, through UI Automation.</summary>
    public UiaScreen Screen { get; } = new();
    /// <summary>Normal / Accessibility Mode on the same engine (PRODUCT_SPEC Addendum E).</summary>
    public ExperienceController Experience { get; }

    private RelayHost(string historyPath, string reasoningPath, string speechPath)
    {
        Core = new RelayCore();
        History = new HistoryStore(historyPath);
        // A FreeLLMAPI router waits on free upstream models that can take over a minute.
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(150) };
        Reasoning = new ReasoningService(http, reasoningPath);
        Speech = new SpeechService(http, speechPath, () => Reasoning.Settings.AllowCloud, freeUrl: () => Reasoning.Settings.FreeUrl);
        var executor = new ActionExecutor(Core, Apps, Reasoning, Screen);
        Experience = new ExperienceController(Hosting.Experience.DefaultPath, () => Screen, SpeakAsync, _voice.StopAll,
            x => _voice.Configure(x.Rate, x.Voice), PressElement);
        _voice.Configure(Experience.Current.Rate, Experience.Current.Voice);
        Screen.Highlight += r => { if (!Experience.Current.Accessibility) Highlight?.Invoke(r); };
        var agent = new AgentPlanner(Reasoning, () => Apps.Apps.Select(a => a.Name));
        Assistant = new Assistant(Core, executor, History, SpeakAsync, _earcons, line => Log?.Invoke(line),
            agent, Reasoning, new Consent(this), (outcome, ct) => Experience.AfterStepAsync(outcome, ct));
        Assistant.StateChanged += s => StateChanged?.Invoke(s);
        Assistant.StepRecorded += r => StepRecorded?.Invoke(r);
        Assistant.StepStarted += (i, n, d) => StepStarted?.Invoke(i, n, d);
        Assistant.StopListeningRequested += () => StopListening("voice command");
    }

    /// <summary>Load installed apps, start speech, and (optionally) register the global hotkey.</summary>
    public static async Task<RelayHost> StartAsync(bool registerHotkey = true, string? historyPath = null, string? reasoningPath = null, string? speechPath = null)
    {
        var host = new RelayHost(historyPath ?? HistoryStore.DefaultPath, reasoningPath ?? ReasoningService.DefaultSettingsPath,
            speechPath ?? SpeechService.DefaultSettingsPath);
        await Task.Run(host.Apps.Refresh);
        host._input = new SpeechInput(host.Apps.Apps.Select(a => a.Name)) { CaptureAudio = host.Speech.IsCloud(SpeechKind.Stt) };
        host._input.AudioLevel += level => host.AudioLevel?.Invoke(level);
        if (registerHotkey)
        {
            host._hotkey = new GlobalHotkey();
            host.HotkeyAvailable = await host._hotkey.Registered;
            host._hotkey.Pressed += host.ToggleListening;
        }
        host._loopStop = new CancellationTokenSource();
        _ = Task.Run(() => host.VoiceLoopAsync(host._loopStop.Token));
        return host;
    }

    public void ToggleListening()
    {
        if (_listening)
        {
            StopListening("hotkey");
        }
        else
        {
            StartListening();
        }
    }

    public void StartListening()
    {
        lock (_gate)
        {
            if (_listening || _input is null)
            {
                return;
            }
            _listening = true;
            _earcons.Listening(); // first, so the acknowledgment is immediate
            _input.Start();
            Assistant.Transition("activate", alwaysOn: true);
        }
        ListeningChanged?.Invoke(true);
    }

    public void StopListening(string reason)
    {
        lock (_gate)
        {
            if (!_listening)
            {
                return;
            }
            _listening = false;
            _earcons.Stopped();
            _input?.Stop();
            CancelCurrent();
            Assistant.Transition("deactivate");
        }
        Log?.Invoke($"listening off ({reason})");
        ListeningChanged?.Invoke(false);
    }

    /// <summary>Stop talking and cancel what is in progress (Esc, "stop", the stop button).</summary>
    public void Interrupt()
    {
        lock (_gate)
        {
            CancelCurrent();
            Assistant.Transition("interrupt");
            Assistant.Transition("settle");
        }
    }

    /// <summary>A command typed or spoken. While a question is pending, this is its answer.</summary>
    public void Submit(string text, float confidence = 1f, bool fromVoice = false)
    {
        text = text.Trim();
        if (text.Length == 0)
        {
            return;
        }
        Heard?.Invoke(text);
        CancellationTokenSource started;
        lock (_gate)
        {
            if (_pendingAnswer is not null)
            {
                _pendingAnswer.TrySetResult(text);
                return;
            }
            // Repeat, more/less detail, explore, pause, switch mode: instant and local, even mid-task.
            if (Experience.LocalCommand(text) is { } local)
            {
                _ = Task.Run(() => local(CancellationToken.None));
                return;
            }
            if (_current is not null)
            {
                if (Assistant.ParseYesNo(text) == false || text.Equals("stop", StringComparison.OrdinalIgnoreCase))
                {
                    _queued = null;
                    CancelCurrent();
                }
                else if (Assistant.ParseYesNo(text) is not null)
                {
                    // A bare yes/no with no question pending is never queued: it must not become
                    // the answer to some later question.
                    Log?.Invoke($"ignored \u201c{text}\u201d: no question is waiting");
                }
                else
                {
                    // Don't drop a request: run it when the current one finishes (latest wins).
                    _queued = (text, confidence, fromVoice);
                    Log?.Invoke($"queued: {text}");
                }
                return;
            }
            started = _current = new CancellationTokenSource();
        }
        BusyChanged?.Invoke(true);
        _ = RunAsync(text, confidence, started);
    }

    /// <summary>Save speech choices and apply them at once (audio capture follows the transcriber).</summary>
    public void SaveSpeech(SpeechSettings settings)
    {
        Speech.Save(settings);
        if (_input is not null)
        {
            _input.CaptureAudio = Speech.IsCloud(SpeechKind.Stt);
        }
        Log?.Invoke(SpeechService.Describe(settings));
    }

    /// <summary>"Press this" while exploring: tap that exact element, authorized like any other step.</summary>
    public void PressElement(UiElement element)
    {
        CancellationTokenSource started;
        lock (_gate)
        {
            if (_current is not null)
            {
                return;
            }
            started = _current = new CancellationTokenSource();
        }
        BusyChanged?.Invoke(true);
        _ = Task.Run(async () =>
        {
            try
            {
                await Assistant.PressElementAsync(element, AskAsync, started.Token);
            }
            catch (OperationCanceledException)
            {
                Log?.Invoke("interrupted");
            }
            finally
            {
                lock (_gate)
                {
                    if (_current == started)
                    {
                        _current = null;
                    }
                }
                started.Dispose();
                BusyChanged?.Invoke(false);
            }
        });
    }

    /// <summary>Answer the pending yes/no question from a button.</summary>
    public void Answer(bool yes) => _pendingAnswer?.TrySetResult(yes ? "yes" : "no");

    private async Task RunAsync(string text, float confidence, CancellationTokenSource cts)
    {
        try
        {
            Experience.BeforeRequest();
            await Assistant.HandleAsync(text, confidence, AskAsync, cts.Token);
        }
        catch (OperationCanceledException)
        {
            Log?.Invoke("interrupted");
        }
        catch (Exception e) when (e is RelayCoreException or InvalidOperationException or HttpRequestException)
        {
            Log?.Invoke($"error: {e.Message}");
            _earcons.Error();
            await SpeakAsync("Something went wrong, so I stopped.", CancellationToken.None);
        }
        finally
        {
            lock (_gate)
            {
                if (_current == cts)
                {
                    _current = null;
                }
            }
            cts.Dispose();
            BusyChanged?.Invoke(false);
            // Replay a queued request only if nothing else started meanwhile, no question is
            // waiting, and (for voice) the user is still listening. Decided under one lock.
            CancellationTokenSource? replay = null;
            (string Text, float Confidence, bool FromVoice)? next = null;
            lock (_gate)
            {
                if (_queued is { } q && _current is null && _pendingAnswer is null && (!q.FromVoice || _listening))
                {
                    next = q;
                    replay = _current = new CancellationTokenSource();
                }
                _queued = null;
            }
            if (next is { } n && replay is not null)
            {
                Heard?.Invoke(n.Text);
                BusyChanged?.Invoke(true);
                _ = RunAsync(n.Text, n.Confidence, replay);
            }
        }
    }

    private async Task<string?> AskAsync(string question, CancellationToken ct)
    {
        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            _pendingAnswer = tcs;
            PendingQuestion = question;
        }
        Asking?.Invoke(question);
        try
        {
            await SpeakAsync(question, ct);
            return await tcs.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
        }
        catch (TimeoutException)
        {
            return null;
        }
        finally
        {
            lock (_gate)
            {
                _pendingAnswer = null;
                PendingQuestion = null;
            }
            Asking?.Invoke(null);
        }
    }

    private async Task SpeakAsync(string text, CancellationToken ct)
    {
        Said?.Invoke(text);
        if (text.Length > 0)
        {
            Experience.LastSpoken = text;
        }
        // NVDA / Narrator running and the user prefers it: the screen reader speaks Relay's words
        // (in its own voice, speed and braille), so the two never talk over each other.
        if (Experience.Current.ScreenReaderSpeaks && NativeScreenReader.IsRunning())
        {
            Announce?.Invoke(text);
            // The screen reader's speech isn't observable: stay deaf for about as long as it talks
            // (~14 characters a second, plus a margin) so Relay never hears its own question.
            Task readerTalking = Task.Delay(TimeSpan.FromMilliseconds(600 + text.Length * 70), CancellationToken.None);
            _input?.SuppressWhile(readerTalking.ContinueWith(_ => true, TaskScheduler.Default));
            await readerTalking;
            return;
        }
        Task<bool> speaking = SpeakCoreAsync(text, ct);
        _input?.SuppressWhile(speaking); // Relay never hears itself, including while a cloud voice loads
        using CancellationTokenRegistration _ = ct.Register(_voice.StopAll);
        await speaking;
    }

    private sealed class Consent(RelayHost host) : IScreenConsent
    {
        public bool ShareScreen
        {
            get => host.Experience.Current.ShareScreen;
            set => host.Experience.Update(host.Experience.Current with { ShareScreen = value });
        }

        public string ProviderName => ReasoningService.Find(host.Reasoning.Settings.ProviderId)?.Name ?? "your reasoning provider";
    }

    private Task<bool> SpeakCoreAsync(string text, CancellationToken ct) =>
        Speaker.SpeakAsync(Speech, _voice, text, line => Log?.Invoke(line), ct);

    private async Task VoiceLoopAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested && _input is not null)
        {
            HeardUtterance heard;
            try
            {
                heard = await _input.Heard.ReadAsync(stop);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            if (!_listening)
            {
                continue;
            }
            if (heard.Audio is { } wav && Speech.IsCloud(SpeechKind.Stt))
            {
                SpeechResult r;
                try
                {
                    r = await Speech.TranscribeAsync(wav, stop);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                if (r.Ok)
                {
                    // Empty means noise. A cloud transcript carries no confidence score, so it is
                    // trusted only when the Windows recognizer independently heard the same words;
                    // otherwise anything that would change something is read back first.
                    if (!string.IsNullOrWhiteSpace(r.Text) && _listening)
                    {
                        Submit(r.Text, CloudConfidence(r.Text, heard), fromVoice: true);
                    }
                    continue;
                }
                Log?.Invoke($"cloud speech to text: {r.Message}");
                if (heard.Text.Length == 0)
                {
                    continue; // Windows couldn't tell either; nothing to act on
                }
                Log?.Invoke("using what Windows heard instead");
            }
            if (heard.Text.Length > 0)
            {
                Submit(heard.Text, heard.Confidence, fromVoice: true);
            }
        }
    }

    /// <summary>
    /// Confidence for a cloud transcript: 1 when the Windows recognizer heard the same words
    /// (ignoring case and punctuation), 0 otherwise, which makes the mis-hearing guard read the
    /// request back before any step that changes something.
    /// </summary>
    internal static float CloudConfidence(string cloudText, HeardUtterance windows) =>
        windows.Text.Length > 0 && Normalize(cloudText) == Normalize(windows.Text) ? 1f : 0f;

    private static string Normalize(string text) =>
        string.Join(' ', new string(text.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private void CancelCurrent()
    {
        _queued = null; // stop, interrupt and stop-listening also cancel anything waiting
        _voice.StopAll();
        _pendingAnswer?.TrySetResult(null);
        _current?.Cancel();
    }

    public void Dispose()
    {
        _loopStop?.Cancel();
        CancelCurrent();
        _hotkey?.Dispose();
        _input?.Dispose();
        _voice.Dispose();
        _earcons.Dispose();
    }
}
