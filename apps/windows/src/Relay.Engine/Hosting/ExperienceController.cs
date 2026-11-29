using System.Text.Json;
using Relay.Engine.Data;
using Relay.Engine.Screen;

namespace Relay.Engine.Hosting;

/// <summary>
/// How Relay talks and looks (PRODUCT_SPEC Addendum E). Switching mode never touches History, keys or
/// provider settings — they live elsewhere.
/// </summary>
public sealed record Experience
{
    /// <summary>"normal" or "accessibility"; null until chosen on first run.</summary>
    public string? Mode { get; init; }
    public Narration Narration { get; init; } = Narration.Balanced;
    /// <summary>Speech speed 0.5–2.0 (mapped onto the Windows voice's rate).</summary>
    public float Rate { get; init; } = 1f;
    /// <summary>Installed Windows voice name; null = the default voice.</summary>
    public string? Voice { get; init; }
    /// <summary>1.0–2.0: zoom for Relay's own windows.</summary>
    public double TextScale { get; init; } = 1.0;
    /// <summary>When NVDA or Narrator is running, let it speak Relay's words (UIA notifications) instead of Relay's own voice.</summary>
    public bool ScreenReaderSpeaks { get; init; } = true;
    /// <summary>The user allowed sending screen contents (never password fields) to the reasoning provider.</summary>
    public bool ShareScreen { get; init; }

    public bool Accessibility => Mode == "accessibility";

    public static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Relay", "experience.json");

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static Experience Load(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<Experience>(File.ReadAllText(path), Json) ?? new() : new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, Json));
    }
}

/// <summary>
/// The two experiences on one engine. Normal Mode: quiet, visual progress and highlights. Accessibility
/// Mode: every step is followed by a spoken Delta announcement at the chosen narration level, and the
/// window in front can be explored, repeated and re-told by voice at any time.
/// </summary>
public sealed class ExperienceController(string path, Func<IScreenAccess> screen, Func<string, CancellationToken, Task> speak, Action stopSpeaking,
    Action<Experience> applied, Action<UiElement> pressElement)
{
    private ScreenSnapshot? _lastScreen;
    private ScreenSnapshot? _explore;
    private int _index = -1;

    public Experience Current { get; private set; } = Experience.Load(path);

    /// <summary>Raised after every change (the desktop app re-applies zoom, voice and labels).</summary>
    public event Action<Experience>? Changed;

    public string LastSpoken { get; set; } = string.Empty;

    public void Update(Experience x)
    {
        Current = x with { Rate = Math.Clamp(x.Rate, 0.5f, 2f), TextScale = Math.Clamp(x.TextScale, 1.0, 2.0) };
        Current.Save(path);
        applied(Current);
        Changed?.Invoke(Current);
    }

    public void BeforeRequest() => _lastScreen = screen().Snapshot();

    /// <summary>After each step: in Accessibility Mode, say what changed.</summary>
    public async Task AfterStepAsync(Outcome outcome, CancellationToken ct)
    {
        if (!Current.Accessibility)
        {
            return;
        }
        await Task.Delay(400, ct);
        ScreenSnapshot? now = screen().Snapshot();
        string? said = Narrator.Delta(_lastScreen, now, Current.Narration);
        _lastScreen = now;
        _explore = null;
        if (said is not null)
        {
            await speak(said, ct);
        }
    }

    /// <summary>Commands about Relay itself or the screen that never need a model; null when <paramref name="text"/> isn't one.</summary>
    public Func<CancellationToken, Task>? LocalCommand(string text)
    {
        string t = text.Trim().TrimEnd('.', '!', '?').ToLowerInvariant().Replace('’', '\'');
        Experience x = Current;
        switch (t)
        {
            case "switch to accessibility mode" or "accessibility mode" or "turn on accessibility mode" or "use accessibility mode":
                return async ct => { Update(x with { Mode = "accessibility" }); await Say("Accessibility Mode is on. I'll describe what changes after every step. Say more detail or less detail any time.", ct); };
            case "switch to normal mode" or "normal mode" or "turn off accessibility mode" or "use normal mode":
                return async ct => { Update(x with { Mode = "normal" }); await Say("Normal Mode is on.", ct); };
            case "repeat" or "repeat that" or "say that again" or "what did you say" or "again":
                return ct => speak(LastSpoken.Length > 0 ? LastSpoken : "I haven't said anything yet.", ct);
            case "pause" or "be quiet" or "quiet":
                return _ => { stopSpeaking(); return Task.CompletedTask; };
            case "slower" or "speak slower" or "talk slower" or "slow down":
                return async ct => { Update(x with { Rate = x.Rate - 0.15f }); await Say("Slower.", ct); };
            case "faster" or "speak faster" or "talk faster" or "speed up":
                return async ct => { Update(x with { Rate = x.Rate + 0.15f }); await Say("Faster.", ct); };
            case "more detail" or "more details" or "tell me more" or "describe more" or "more":
                return async ct => { Update(x with { Narration = x.Narration.Up() }); await DescribeNowAsync(Current.Narration, ct); };
            case "less detail" or "less details" or "be brief" or "shorter" or "less":
                return async ct => { Update(x with { Narration = x.Narration.Down() }); await Say($"I'll say less: {Current.Narration.ToString().ToLowerInvariant()} narration.", ct); };
            case "read everything" or "read the whole screen" or "read all" or "read the entire screen" or "explore the screen" or "explore":
                return ct => DescribeNowAsync(Narration.Complete, ct);
        }
        if (t is "next item" or "next element" || (t == "next" && _explore is not null))
        {
            return ct => MoveAsync(+1, ct);
        }
        if (t is "previous item" or "previous element" or "go back one" || (t == "previous" && _explore is not null))
        {
            return ct => MoveAsync(-1, ct);
        }
        if (t is "first item" or "start over" or "top of the screen")
        {
            return ct => { _index = -1; return MoveAsync(+1, ct); };
        }
        if (t is "press this" or "tap this" or "activate" or "open this" or "select this" or "press it" or "click this" or "click it")
        {
            UiElement? e = _explore?.Elements.ElementAtOrDefault(_index);
            return e is null ? ct => Say("Say “next item” first to choose something.", ct) : _ => { pressElement(e); return Task.CompletedTask; }; // the element itself, never its label as a command
        }
        return null;
    }

    private async Task MoveAsync(int step, CancellationToken ct)
    {
        if (_explore is null)
        {
            ScreenSnapshot? s = screen().Snapshot();
            if (s is null)
            {
                await Say("I can't read the window in front.", ct);
                return;
            }
            _explore = s with { Elements = s.Elements.Where(e => e.Label.Length > 0).ToList() };
            _index = -1;
        }
        if (_explore.Elements.Count == 0)
        {
            await Say("There's nothing to read here.", ct);
            return;
        }
        _index = Math.Clamp(_index + step, 0, _explore.Elements.Count - 1);
        string edge = step > 0 && _index == _explore.Elements.Count - 1 ? " Last item." : step < 0 && _index == 0 ? " First item." : string.Empty;
        await Say($"{Narrator.Spoken(_explore.Elements[_index])}.{edge}", ct);
    }

    private async Task DescribeNowAsync(Narration level, CancellationToken ct)
    {
        ScreenSnapshot? s = screen().Snapshot();
        if (s is null)
        {
            await Say("I can't read the window in front.", ct);
            return;
        }
        _explore = s with { Elements = s.Elements.Where(e => e.Label.Length > 0).ToList() };
        _index = -1;
        await Say(Narrator.Describe(s, level), ct);
    }

    private Task Say(string text, CancellationToken ct) => speak(text, ct);
}
