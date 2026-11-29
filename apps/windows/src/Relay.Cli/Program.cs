using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Relay.Engine;
using Relay.Engine.Core;
using Relay.Engine.Data;
using Relay.Engine.Execution;
using Relay.Engine.Hosting;
using Relay.Engine.Platform;
using Relay.Engine.Providers;
using Relay.Engine.Speech;

// relay — command-line host for the Windows engine (same engine as the desktop app).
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
        "ai" => await Ai(args.Skip(1).ToArray()),
        "speech" => await SpeechCommand(args.Skip(1).ToArray()),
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
        relay — voice control for Windows

          relay listen            Ctrl+Alt+Space turns always-on listening on; press again to turn it off
          relay say "<words>"     run a command from text (add --quiet to skip speech)
          relay plan "<words>"    show how Relay understands a command, without running it
          relay history [n]       what Relay has done, newest first
          relay apps [filter]     installed apps Relay can open
          relay key set|status|remove <provider>        API keys in Windows Credential Manager
          relay ai status | test <provider> | use <provider> <model> [--cloud] [--url <base>]
          relay speech status | use stt|tts <provider> [--model m] [--voice v] [--lang l] [--url u]
          relay speech test stt|tts      real round trip with the chosen speech provider
          relay speech say "<words>"     speak with the chosen voice (cloud voice falls back to Windows)
          relay doctor            check speech, microphone, hotkey and storage
        """);
    return 0;
}

static async Task<int> Say(string utterance, bool speakAloud)
{
    if (string.IsNullOrWhiteSpace(utterance))
    {
        Console.Error.WriteLine("Usage: relay say \"open notepad and type hello\"");
        return 2;
    }
    var core = new RelayCore();
    var apps = new AppCatalog();
    var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    var reasoning = new ReasoningService(http, ReasoningService.DefaultSettingsPath);
    var speech = new SpeechService(http, SpeechService.DefaultSettingsPath, () => reasoning.Settings.AllowCloud);
    var executor = new ActionExecutor(core, apps, reasoning, new Relay.Engine.Screen.UiaScreen());
    using var voice = new SpeechOutput();
    using var earcons = new Earcons { Enabled = speakAloud };
    Func<string, CancellationToken, Task> speak = speakAloud
        ? async (text, ct) => { using CancellationTokenRegistration _ = ct.Register(voice.StopAll); await Speaker.SpeakAsync(speech, voice, text, Console.WriteLine, ct); }
        : (_, _) => Task.CompletedTask;
    var agent = new AgentPlanner(reasoning, () => apps.Apps.Select(a => a.Name));
    Assistant? assistant = null;
    assistant = new Assistant(core, executor, new HistoryStore(HistoryStore.DefaultPath), speak, earcons, Console.WriteLine,
        agent, reasoning, new ConsoleConsent(reasoning));
    Console.WriteLine($"you: {utterance}");
    await assistant.HandleAsync(utterance, confidence: 1f, async (question, ct) =>
    {
        Console.WriteLine($"relay: {question}");
        await speak(question, ct);
        Console.Write("you (yes/no): ");
        return await Task.Run(Console.ReadLine, ct);
    }, CancellationToken.None);
    return 0;
}

static async Task<int> Listen()
{
    Console.WriteLine("Loading installed apps…");
    using RelayHost host = await RelayHost.StartAsync();
    if (!host.HotkeyAvailable)
    {
        Console.Error.WriteLine("Ctrl+Alt+Space is already used by another app, so Relay can't use it. Close that app or pick another shortcut.");
        return 2;
    }
    host.Log += Console.WriteLine;
    host.Heard += t => Console.WriteLine($"you: {t}");
    host.Said += t => Console.WriteLine($"relay: {t}");
    host.ListeningChanged += on => Console.WriteLine(on ? "— listening on. Speak a command; Ctrl+Alt+Space again to stop." : "— listening off");
    host.StateChanged += s => Console.Title = $"relay — {s.State.Replace('_', ' ')}{(s.AlwaysOn ? " (always on)" : "")}";

    using var quit = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; quit.Cancel(); };
    Console.WriteLine($"Relay is ready. {host.Apps.Apps.Count} apps found. Press Ctrl+Alt+Space to start listening, Ctrl+C to quit.");
    try
    {
        await Task.Delay(Timeout.Infinite, quit.Token);
    }
    catch (OperationCanceledException)
    {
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

static async Task<int> Ai(string[] a)
{
    var service = new ReasoningService(new HttpClient { Timeout = TimeSpan.FromSeconds(30) }, ReasoningService.DefaultSettingsPath);
    string sub = a.Length > 0 ? a[0] : "status";
    string? Flag(string name) => Array.IndexOf(a, name) is int i and >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    switch (sub)
    {
        case "status":
            ReasoningSettings s = service.Settings;
            Console.WriteLine($"provider: {ReasoningService.Find(s.ProviderId)?.Name ?? "none"}  model: {s.Model ?? "none"}  cloud allowed: {s.AllowCloud}");
            Console.WriteLine(service.IsConfigured(out string why) ? "ready to answer questions" : why);
            Console.WriteLine("providers: " + string.Join(", ", ReasoningService.Catalog.Select(p => p.Id)));
            return 0;
        case "test" when a.Length > 1:
        {
            if (a.Contains("--cloud"))
            {
                service.Save(service.Settings with { AllowCloud = true });
            }
            ProviderResult r = await service.TestAsync(a[1], Flag("--url"), CancellationToken.None);
            Console.WriteLine(r.Message);
            foreach (string m in r.Models.Take(40))
            {
                Console.WriteLine($"  {m}");
            }
            return r.Ok ? 0 : 1;
        }
        case "use" when a.Length > 2:
            if (ReasoningService.Find(a[1]) is null)
            {
                Console.Error.WriteLine($"Unknown provider {a[1]}.");
                return 2;
            }
            service.Save(new ReasoningSettings
            {
                ProviderId = a[1],
                Model = a[2],
                CustomBaseUrl = Flag("--url"),
                AllowCloud = a.Contains("--cloud") || service.Settings.AllowCloud,
            });
            Console.WriteLine(service.IsConfigured(out string reason) ? $"Questions will be answered by {a[1]} ({a[2]})." : reason);
            return 0;
        default:
            Console.Error.WriteLine("Usage: relay ai status | test <provider> [--cloud] [--url <base>] | use <provider> <model> [--cloud] [--url <base>]");
            return 2;
    }
}

static async Task<int> SpeechCommand(string[] a)
{
    var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    var reasoning = new ReasoningService(http, ReasoningService.DefaultSettingsPath);
    var speech = new SpeechService(http, SpeechService.DefaultSettingsPath, () => reasoning.Settings.AllowCloud);
    string? Flag(string name) => Array.IndexOf(a, name) is int i and >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    SpeechKind? Kind(int i) => a.Length > i ? a[i] switch { "stt" => SpeechKind.Stt, "tts" => SpeechKind.Tts, _ => null } : null;
    string sub = a.Length > 0 ? a[0] : "status";
    switch (sub)
    {
        case "status":
            Console.WriteLine(SpeechService.Describe(speech.Settings) + $"; cloud allowed: {reasoning.Settings.AllowCloud}");
            foreach (SpeechKind k in new[] { SpeechKind.Stt, SpeechKind.Tts })
            {
                Console.WriteLine($"  {k}: " + (speech.IsReady(k, out string why) ? "ready" : why));
            }
            Console.WriteLine("providers: " + string.Join(", ", SpeechService.Catalog.Select(p => p.Id)));
            return 0;
        case "use" when Kind(1) is { } kind && a.Length > 2:
        {
            if (SpeechService.Find(a[2]) is null)
            {
                Console.Error.WriteLine($"Unknown speech provider {a[2]}.");
                return 2;
            }
            SpeechSettings cur = speech.Settings;
            SpeechSettings next = kind == SpeechKind.Stt
                ? cur with { SttProvider = a[2], SttModel = Flag("--model"), SttLanguage = Flag("--lang") }
                : cur with { TtsProvider = a[2], TtsModel = Flag("--model"), TtsVoice = Flag("--voice"), TtsLanguage = Flag("--lang") };
            if (Flag("--url") is { } url)
            {
                next = next with { CustomBaseUrl = url };
            }
            speech.Save(next);
            Console.WriteLine(SpeechService.Describe(next));
            Console.WriteLine(speech.IsReady(kind, out string reason) ? "ready" : reason);
            return 0;
        }
        case "test" when Kind(1) is { } kind:
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            SpeechResult r = await speech.TestAsync(kind, CancellationToken.None);
            Console.WriteLine($"{r.Message}  [{sw.ElapsedMilliseconds} ms]");
            if (r.Audio is { } clips)
            {
                Console.WriteLine($"  {clips.Count} WAV clip(s), {clips.Sum(c => c.Length)} bytes; playing…");
                using var output = new SpeechOutput();
                await output.PlayAsync(clips);
            }
            return r.Ok ? 0 : 1;
        }
        case "say" when a.Length > 1:
        {
            string text = string.Join(' ', a.Skip(1));
            using var output = new SpeechOutput();
            if (speech.IsCloud(SpeechKind.Tts))
            {
                SpeechResult r = await speech.SynthesizeAsync(text, CancellationToken.None);
                if (r.Ok)
                {
                    await output.PlayAsync(r.Audio!);
                    return 0;
                }
                Console.Error.WriteLine($"{r.Message} Using the Windows voice.");
            }
            await output.SpeakAsync(text);
            return 0;
        }
        default:
            Console.Error.WriteLine("Usage: relay speech status | use stt|tts <provider> [--model m] [--voice v] [--lang l] [--url u] | test stt|tts | say \"<words>\"");
            return 2;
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
        Line(ok, "hotkey", ok ? "Ctrl+Alt+Space available" : "Ctrl+Alt+Space is taken by another app (is Relay already running?)");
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

    var reasoning = new ReasoningService(new HttpClient(), ReasoningService.DefaultSettingsPath);
    Console.WriteLine($"info  {"questions",-22} {(reasoning.IsConfigured(out string why) ? "provider ready" : why)}");

    Console.WriteLine(problems == 0 ? "All checks passed." : $"{problems} problem(s) found.");
    return problems == 0 ? 0 : 1;
}

/// <summary>The CLI asks for screen consent like the app does, but keeps the answer for this run only.</summary>
sealed class ConsoleConsent(ReasoningService reasoning) : IScreenConsent
{
    public bool ShareScreen { get; set; }
    public string ProviderName => ReasoningService.Find(reasoning.Settings.ProviderId)?.Name ?? "your reasoning provider";
}
