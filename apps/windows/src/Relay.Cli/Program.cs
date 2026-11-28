using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Relay.Engine;
using Relay.Engine.Core;
using Relay.Engine.Data;
using Relay.Engine.Execution;
using Relay.Engine.Platform;
using Relay.Engine.Speech;

// relay — headless Windows engine host. The desktop UI (palette, History, API setup) comes later
// and will drive the same engine.
Console.OutputEncoding = Encoding.UTF8;
string command = args.Length > 0 ? args[0].ToLowerInvariant() : "help";
string rest = string.Join(' ', args.Skip(1).Where(a => !a.StartsWith("--", StringComparison.Ordinal)));

try
{
    return command switch
    {
        "listen" => await Listen(),
        "say" => await Say(rest, speakAloud: !args.Contains("--quiet")),
        "plan" => Plan(rest),
        "history" => History(int.TryParse(rest, out int n) ? n : 20),
        "apps" => Apps(rest),
        "key" => Key(args.Skip(1).ToArray()),
        "doctor" => await Doctor(),
        _ => Help(),
    };
}
catch (DllNotFoundException e)
{
    Console.Error.WriteLine($"relay_core.dll is missing next to relay.exe ({e.Message}). Rebuild with cargo available.");
    return 3;
}

static int Help()
{
    Console.WriteLine("""
        relay — voice control for Windows (engine preview)

          relay listen            Ctrl+Alt+Space turns always-on listening on; press again to turn it off
          relay say "<words>"     run a command from text (add --quiet to skip speech)
          relay plan "<words>"    show how Relay understands a command, without running it
          relay history [n]       what Relay has done, newest first
          relay apps [filter]     installed apps Relay can open
          relay key set|status|remove <provider>   API keys in Windows Credential Manager
          relay doctor            check speech, microphone, hotkey and storage
        """);
    return 0;
}

static (RelayCore Core, AppCatalog Apps, HistoryStore History, ActionExecutor Executor) Engine()
{
    var core = new RelayCore();
    var apps = new AppCatalog();
    return (core, apps, new HistoryStore(HistoryStore.DefaultPath), new ActionExecutor(core, apps));
}

static async Task<int> Say(string utterance, bool speakAloud)
{
    if (string.IsNullOrWhiteSpace(utterance))
    {
        Console.Error.WriteLine("Usage: relay say \"open notepad and type hello\"");
        return 2;
    }
    var (core, apps, history, executor) = Engine();
    using var voice = new SpeechOutput();
    using var earcons = new Earcons { Enabled = speakAloud };
    Func<string, CancellationToken, Task> speak = speakAloud
        ? async (text, ct) => { using CancellationTokenRegistration _ = ct.Register(voice.StopAll); await voice.SpeakAsync(text); }
        : (_, _) => Task.CompletedTask;
    var assistant = new Assistant(core, executor, history, speak, earcons, Console.WriteLine);
    Console.WriteLine($"you: {utterance}");
    await assistant.HandleAsync(utterance, confidence: 1f, async (question, ct) =>
    {
        Console.WriteLine($"relay: {question}");
        if (speakAloud)
        {
            await speak(question, ct);
        }
        Console.Write("you (yes/no): ");
        return await Task.Run(Console.ReadLine, ct);
    }, CancellationToken.None);
    return 0;
}

static async Task<int> Listen()
{
    var (core, apps, history, executor) = Engine();
    Console.WriteLine("Loading installed apps…");
    apps.Refresh();

    using var hotkey = new GlobalHotkey();
    if (!await hotkey.Registered)
    {
        Console.Error.WriteLine("Ctrl+Alt+Space is already used by another app, so Relay can't use it. Close that app or pick another shortcut.");
        return 2;
    }

    using var voice = new SpeechOutput();
    using var earcons = new Earcons();
    using var input = new SpeechInput(apps.Apps.Select(a => a.Name));
    using var quit = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; quit.Cancel(); };

    async Task Speak(string text, CancellationToken ct)
    {
        Task<bool> speaking = voice.SpeakAsync(text);
        input.SuppressWhile(speaking);
        using CancellationTokenRegistration _ = ct.Register(voice.StopAll);
        await speaking;
    }

    var assistant = new Assistant(core, executor, history, Speak, earcons, Console.WriteLine);
    assistant.StateChanged += s => Console.Title = $"relay — {s.State.Replace('_', ' ')}{(s.AlwaysOn ? " (always on)" : "")}";

    bool alwaysOn = false;
    CancellationTokenSource? current = null;
    object gate = new();

    void TurnOff(string reason)
    {
        lock (gate)
        {
            if (!alwaysOn)
            {
                return;
            }
            alwaysOn = false;
            earcons.Stopped();
            input.Stop();
            voice.StopAll();
            current?.Cancel();
            assistant.Transition("deactivate");
            Console.WriteLine($"— listening off ({reason})");
        }
    }

    hotkey.Pressed += () =>
    {
        var sw = Stopwatch.StartNew();
        lock (gate)
        {
            if (alwaysOn)
            {
                TurnOff("hotkey");
                return;
            }
            alwaysOn = true;
            earcons.Listening();
            long ackMs = sw.ElapsedMilliseconds;
            input.Start();
            assistant.Transition("activate", alwaysOn: true);
            Console.WriteLine($"— listening on (earcon after {ackMs} ms). Speak a command; Ctrl+Alt+Space again to stop.");
        }
    };
    assistant.StopListeningRequested += () => TurnOff("voice command");

    async Task<string?> AskByVoice(string question, CancellationToken ct)
    {
        Console.WriteLine($"relay: {question}");
        await Speak(question, ct);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            HeardUtterance reply = await input.Heard.ReadAsync(timeout.Token);
            Console.WriteLine($"you: {reply.Text}");
            return reply.Text;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    Console.WriteLine($"Relay is ready. {apps.Apps.Count} apps found. Press Ctrl+Alt+Space to start listening, Ctrl+C to quit.");
    try
    {
        while (!quit.IsCancellationRequested)
        {
            HeardUtterance heard = await input.Heard.ReadAsync(quit.Token);
            if (!alwaysOn)
            {
                continue;
            }
            Console.WriteLine($"you: {heard.Text}  (confidence {heard.Confidence:0.00})");
            CancellationTokenSource cts;
            lock (gate)
            {
                cts = current = CancellationTokenSource.CreateLinkedTokenSource(quit.Token);
            }
            try
            {
                await assistant.HandleAsync(heard.Text, heard.Confidence, AskByVoice, cts.Token);
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("— interrupted");
            }
            finally
            {
                cts.Dispose();
            }
        }
    }
    catch (OperationCanceledException)
    {
        // Ctrl+C
    }
    Console.WriteLine("Bye.");
    return 0;
}

static int Plan(string utterance)
{
    var core = new RelayCore();
    JsonNode result = core.Call(new JsonObject { ["op"] = "plan", ["utterance"] = utterance, ["final"] = true, ["autonomy"] = "assist" });
    Console.WriteLine(result.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    return 0;
}

static int History(int count)
{
    var store = new HistoryStore(HistoryStore.DefaultPath);
    IReadOnlyList<HistoryEntry> entries = store.Recent(count);
    Console.WriteLine($"{store.CompletedCount()} verified actions done.");
    if (entries.Count == 0)
    {
        Console.WriteLine("Nothing done yet.");
    }
    foreach (HistoryEntry e in entries)
    {
        string mark = e.Outcome switch
        {
            Outcome.Completed => "✓",
            Outcome.Failed => "⚠",
            Outcome.Pending or Outcome.Unverified => "◌",
            _ => "–",
        };
        Console.WriteLine($"{mark} {e.At:dd MMM HH:mm}  {e.Description}  [{e.Outcome.ToString().ToLowerInvariant()}]  {e.Detail}");
    }
    return 0;
}

static int Apps(string filter)
{
    var catalog = new AppCatalog();
    catalog.Refresh();
    var list = catalog.Apps.Where(a => filter.Length == 0 || a.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
    foreach (InstalledApp a in list)
    {
        Console.WriteLine(a.Name);
    }
    Console.WriteLine($"— {list.Count} of {catalog.Apps.Count} apps");
    return 0;
}

static int Key(string[] a)
{
    if (a.Length < 2 || a[0] is not ("set" or "status" or "remove"))
    {
        Console.Error.WriteLine("Usage: relay key set|status|remove <provider>   e.g. relay key set openai");
        return 2;
    }
    string provider = a[1].ToLowerInvariant();
    switch (a[0])
    {
        case "set":
            Console.Write($"Paste the {provider} API key (input hidden), then press Enter: ");
            string secret = ReadHidden();
            if (secret.Length == 0)
            {
                Console.Error.WriteLine("No key entered; nothing saved.");
                return 2;
            }
            CredentialStore.Save(provider, secret);
            Console.WriteLine($"Saved to Windows Credential Manager as Relay/provider/{provider} ({CredentialStore.Mask(secret)}).");
            return 0;
        case "status":
            string? key = CredentialStore.Read(provider);
            Console.WriteLine(key is null ? $"{provider}: not set" : $"{provider}: set ({CredentialStore.Mask(key)})");
            return 0;
        default:
            Console.WriteLine(CredentialStore.Delete(provider) ? $"{provider}: removed" : $"{provider}: was not set");
            return 0;
    }
}

static string ReadHidden()
{
    var sb = new StringBuilder();
    while (true)
    {
        ConsoleKeyInfo k = Console.ReadKey(intercept: true);
        if (k.Key == ConsoleKey.Enter)
        {
            Console.WriteLine();
            return sb.ToString().Trim();
        }
        if (k.Key == ConsoleKey.Backspace && sb.Length > 0)
        {
            sb.Length--;
        }
        else if (!char.IsControl(k.KeyChar))
        {
            sb.Append(k.KeyChar);
        }
    }
}

static async Task<int> Doctor()
{
    int problems = 0;
    void Line(bool ok, string what, string detail)
    {
        Console.WriteLine($"{(ok ? "ok  " : "FAIL")}  {what,-22} {detail}");
        if (!ok)
        {
            problems++;
        }
    }

    try
    {
        var core = new RelayCore();
        JsonNode v = core.Call(new JsonObject { ["op"] = "version" });
        Line(true, "relay-core", $"ABI {v["abi"]}, crate {v["crate"]}");
    }
    catch (Exception e) when (e is DllNotFoundException or RelayCoreException or InvalidOperationException)
    {
        Line(false, "relay-core", e.Message);
    }

    IReadOnlyList<string> recognizers = SpeechInput.InstalledRecognizers();
    Line(recognizers.Count > 0, "speech recognition", recognizers.Count > 0 ? string.Join(", ", recognizers) + " (offline, Windows)" : "no recognizer installed");

    using (var voice = new SpeechOutput())
    {
        Line(voice.Voices.Count > 0, "speech output", string.Join(", ", voice.Voices));
    }

    var catalog = new AppCatalog();
    try
    {
        catalog.Refresh();
        Line(catalog.Apps.Count > 0, "installed apps", $"{catalog.Apps.Count} found");
    }
    catch (InvalidOperationException e)
    {
        Line(false, "installed apps", e.InnerException?.Message ?? e.Message);
    }

    using (var hotkey = new GlobalHotkey())
    {
        bool ok = await hotkey.Registered;
        Line(ok, "hotkey", ok ? "Ctrl+Alt+Space available" : "Ctrl+Alt+Space is taken by another app");
    }

    try
    {
        float level = SystemVolume.GetLevel();
        Line(true, "audio output", $"volume {(int)Math.Round(level * 100)}%, muted {SystemVolume.GetMute()}");
    }
    catch (System.Runtime.InteropServices.COMException e)
    {
        Line(false, "audio output", e.Message);
    }

    var store = new HistoryStore(HistoryStore.DefaultPath);
    Line(true, "history", $"{HistoryStore.DefaultPath} ({store.CompletedCount()} verified actions)");

    Console.WriteLine(problems == 0 ? "All checks passed." : $"{problems} problem(s) found.");
    return problems == 0 ? 0 : 1;
}
