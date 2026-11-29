using System.Diagnostics;
using System.Globalization;
using Relay.Engine.Core;
using Relay.Engine.Data;
using Relay.Engine.Platform;

namespace Relay.Engine.Execution;

/// <summary>What one action did, as observed.</summary>
/// <param name="Outcome">Observed result.</param>
/// <param name="Spoken">Short sentence for the user.</param>
/// <param name="Detail">Evidence for History (what was checked).</param>
/// <param name="Window">Window the action produced or focused, for the next step to target.</param>
/// <param name="Suggestion">A close match to offer ("did you mean...?") instead of guessing.</param>
public sealed record ActionResult(Outcome Outcome, string Spoken, string Detail, WindowInfo? Window = null, InstalledApp? Suggestion = null);

/// <summary>
/// Runs policy-approved actions on Windows and verifies them. A dispatched command is never
/// reported as done: each action either observes its result or says it could not.
/// </summary>
public sealed class ActionExecutor(RelayCore core, AppCatalog catalog, Providers.ReasoningService? reasoning = null, Screen.IScreenAccess? screen = null)
{
    /// <summary>The window in front as seen by UI Automation (null in tests / the CLI without a screen).</summary>
    public Screen.IScreenAccess? Screen => screen;

    /// <summary>True when <paramref name="name"/> matches an installed app closely enough to open it directly.</summary>
    public bool KnowsApp(string name)
    {
        if (catalog.Apps.Any(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }
        NameMatch? best = core.ResolveName(name, catalog.Apps.Select(a => a.Name), 1).FirstOrDefault();
        return best is not null && best.Score >= 0.85f;
    }

    private const float SureMatch = 0.80f;
    private const float PossibleMatch = 0.60f;
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(200);

    public async Task<ActionResult> ExecuteAsync(RelayAction action, WindowInfo? previousWindow, CancellationToken ct)
    {
        return action switch
        {
            OpenApp a => await OpenAppAsync(a.App, ct),
            OpenUrl u => await OpenUrlAsync(u.Url, u.Label, u.Label, ct),
            WebSearch s => await OpenUrlAsync(s.Url, s.Site, $"{s.Site} results for “{s.Query}”", ct),
            SwitchTo s => await SwitchToAsync(s.App, ct),
            CloseApp c => await CloseAppAsync(c.App, ct),
            CloseActiveWindow => await CloseForegroundAsync(ct),
            TypeText t => await TypeAsync(t.Text, previousWindow, ct),
            Volume v => ChangeVolume(v.Change),
            Media m => PressMedia(m.Command),
            TellTime => new ActionResult(Outcome.Completed, $"It's {DateTime.Now.ToString("h:mm tt", CultureInfo.InvariantCulture)}.", "local clock"),
            TellDate => new ActionResult(Outcome.Completed, $"It's {DateTime.Now.ToString("dddd, d MMMM", CultureInfo.InvariantCulture)}.", "local clock"),
            Ask q => await AnswerAsync(q.Question, ct),
            Stop or StopListening => new ActionResult(Outcome.Completed, string.Empty, "handled by the assistant"),
            Tap t => await OnScreenAsync($"press {t.Label}", s => s.TapAsync(t.Target, secondary: false, t.Label), ct),
            LongPress l => await OnScreenAsync($"right-click {l.Label}", s => s.TapAsync(l.Target, secondary: true, l.Label), ct),
            SetText f => Fill(f),
            Scroll sc => await OnScreenAsync("scroll", s => Task.FromResult(s.Scroll(sc.Direction, sc.Target)), ct),
            PressKey k => await OnScreenAsync($"press {k.Key}", s => Task.FromResult(s.PressKey(k.Key)), ct),
            Back => await OnScreenAsync("go back", s => Task.FromResult(s.Back()), ct),
            Home => await OnScreenAsync("show the desktop", s => Task.FromResult(s.Home()), ct),
            ComposeMessage m => Compose(m),
            TapLabel or DescribeScreen => new ActionResult(Outcome.Failed, "I couldn't find that on the screen.", "not resolved"),
            _ => new ActionResult(Outcome.Failed, "I don't know how to do that on Windows yet.", $"unsupported action {action.GetType().Name}"),
        };
    }

    /// <summary>Do something in the window in front and check the screen changed; unchanged is reported as not confirmed.</summary>
    private async Task<ActionResult> OnScreenAsync(string what, Func<Screen.IScreenAccess, Task<string?>> act, CancellationToken ct)
    {
        if (screen is null)
        {
            return new ActionResult(Outcome.Failed, "I can't act on the screen from here.", "no screen access");
        }
        int? before = screen.PeekSignature(); // never renumber elements between approval and action
        IntPtr fgBefore = WindowManager.Foreground()?.Handle ?? IntPtr.Zero;
        if (await act(screen) is { } why)
        {
            return new ActionResult(Outcome.Failed, why, $"refused: {what}");
        }
        for (int waited = 0; waited < 1500; waited += 150)
        {
            await Task.Delay(150, ct);
            if ((WindowManager.Foreground()?.Handle ?? IntPtr.Zero) != fgBefore || screen.PeekSignature() != before)
            {
                return new ActionResult(Outcome.Completed, string.Empty, $"screen changed after {what}");
            }
        }
        return new ActionResult(Outcome.Pending, string.Empty, $"no visible change after {what}");
    }

    private ActionResult Fill(SetText f)
    {
        if (screen is null)
        {
            return new ActionResult(Outcome.Failed, "I can't act on the screen from here.", "no screen access");
        }
        (string? why, string? text) = screen.SetText(f.Target, f.Text);
        if (why is not null)
        {
            return new ActionResult(Outcome.Failed, why, "not filled");
        }
        return text is null || text == f.Text
            ? new ActionResult(Outcome.Completed, string.Empty, text is null ? "typed (no read-back available)" : "field text read back")
            : new ActionResult(Outcome.Pending, "I filled it, but the field shows something different.", "read back did not match");
    }

    /// <summary>Opens the default mail app on a new email with the text written (not sent). Windows has no SMS.</summary>
    private static ActionResult Compose(ComposeMessage m)
    {
        if (m.Channel != "email")
        {
            return new ActionResult(Outcome.Failed, "This computer can't send text messages. Ask me on your phone.", "sms not available on Windows");
        }
        string uri = $"mailto:{Uri.EscapeDataString(m.To.Trim())}?body={Uri.EscapeDataString(m.Text)}";
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
            return new ActionResult(Outcome.Pending, string.Empty, "mail app asked to open a draft");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return new ActionResult(Outcome.Failed, "There's no email app set up on this computer.", "no mailto handler");
        }
    }

    private async Task<ActionResult> AnswerAsync(string question, CancellationToken ct)
    {
        if (reasoning is null)
        {
            return new ActionResult(Outcome.Failed, "I can't answer questions yet. Add a reasoning provider in API setup.", "no reasoning service");
        }
        Providers.ProviderResult r = await reasoning.AskAsync(question, ct);
        string provider = Providers.ReasoningService.Find(reasoning.Settings.ProviderId)?.Name ?? "provider";
        return r.Ok
            ? new ActionResult(Outcome.Completed, r.Message, $"answered by {provider} ({reasoning.Settings.Model})")
            : new ActionResult(Outcome.Failed, r.Message, $"{provider}: {r.Message}");
    }

    /// <summary>Launch a catalog entry the user agreed to (after a "did you mean" question).</summary>
    public Task<ActionResult> LaunchAsync(InstalledApp app, CancellationToken ct) => LaunchAndVerifyAsync(app, ct);

    private async Task<ActionResult> OpenAppAsync(string spoken, CancellationToken ct)
    {
        IReadOnlyList<InstalledApp> apps = catalog.Apps;
        NameMatch? best = core.ResolveName(spoken, apps.Select(a => a.Name), 1).FirstOrDefault();
        if (best is null || best.Score < PossibleMatch)
        {
            return new ActionResult(Outcome.Failed, $"I couldn't find an app called {spoken}.", $"no installed app matched '{spoken}'");
        }
        InstalledApp app = apps.First(a => a.Name == best.Candidate);
        if (best.Score < SureMatch)
        {
            return new ActionResult(Outcome.Pending, $"Did you mean {app.Name}?", $"weak match {best.Score:0.00}", Suggestion: app);
        }
        return await LaunchAndVerifyAsync(app, ct);
    }

    private async Task<ActionResult> LaunchAndVerifyAsync(InstalledApp app, CancellationToken ct)
    {
        HashSet<IntPtr> before = WindowManager.VisibleWindows().Select(w => w.Handle).ToHashSet();
        try
        {
            using Process? _ = AppCatalog.Launch(app);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return new ActionResult(Outcome.Failed, $"Windows wouldn't open {app.Name}.", e.Message);
        }
        WindowInfo? window = await WaitForAsync(() =>
        {
            WindowInfo? fg = WindowManager.Foreground();
            if (fg is not null && Matches(app.Name, fg))
            {
                return fg;
            }
            return WindowManager.VisibleWindows().FirstOrDefault(w => !before.Contains(w.Handle) && Matches(app.Name, w));
        }, TimeSpan.FromSeconds(10), ct);
        return window is null
            ? new ActionResult(Outcome.Unverified, $"I asked Windows to open {app.Name}, but I can't see its window yet.", $"launched {app.AppId}; no window within 10 s")
            : new ActionResult(Outcome.Completed, $"Opened {app.Name}.", $"window “{window.Title}” ({window.ProcessName})", window);
    }

    private static async Task<ActionResult> OpenUrlAsync(string url, string titleHint, string spokenName, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return new ActionResult(Outcome.Failed, "That address doesn't look safe to open.", $"refused non-web URL '{url}'");
        }
        try
        {
            using Process? _ = Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            return new ActionResult(Outcome.Failed, "I couldn't open your browser.", e.Message);
        }
        string word = titleHint.Split(' ')[0];
        WindowInfo? window = await WaitForAsync(() =>
        {
            WindowInfo? fg = WindowManager.Foreground();
            return fg is not null && fg.Title.Contains(word, StringComparison.OrdinalIgnoreCase) ? fg : null;
        }, TimeSpan.FromSeconds(8), ct);
        return window is null
            ? new ActionResult(Outcome.Unverified, $"Opening {spokenName}.", $"sent {uri.AbsoluteUri} to the default browser; title did not show '{word}' within 8 s")
            : new ActionResult(Outcome.Completed, $"Opened {spokenName}.", $"browser window “{window.Title}”", window);
    }

    private async Task<ActionResult> SwitchToAsync(string spoken, CancellationToken ct)
    {
        WindowInfo? target = FindWindow(spoken);
        if (target is null)
        {
            // Not running: opening it is what the user wants.
            ActionResult opened = await OpenAppAsync(spoken, ct);
            return opened.Outcome == Outcome.Completed
                ? opened with { Spoken = $"{spoken} wasn't open, so I opened it." }
                : opened;
        }
        bool focused = WindowManager.Focus(target.Handle);
        return focused
            ? new ActionResult(Outcome.Completed, $"Switched to {Short(target)}.", $"foreground is now “{target.Title}”", target)
            : new ActionResult(Outcome.Failed, $"Windows didn't let me bring {Short(target)} to the front.", "SetForegroundWindow refused; foreground unchanged");
    }

    private async Task<ActionResult> CloseAppAsync(string spoken, CancellationToken ct)
    {
        List<WindowInfo> windows = FindWindows(spoken);
        if (windows.Count == 0)
        {
            return new ActionResult(Outcome.Failed, $"{spoken} isn't open.", "no matching window");
        }
        return await CloseAndVerifyAsync(windows, Short(windows[0]), ct);
    }

    private async Task<ActionResult> CloseForegroundAsync(CancellationToken ct)
    {
        WindowInfo? fg = WindowManager.Foreground();
        if (fg is null || fg.ProcessId == Environment.ProcessId || WindowManager.IsShellWindow(fg.Handle))
        {
            return new ActionResult(Outcome.Failed, "There's no app window in front to close.", "foreground is the desktop, taskbar or Relay");
        }
        return await CloseAndVerifyAsync([fg], Short(fg), ct);
    }

    private static async Task<ActionResult> CloseAndVerifyAsync(List<WindowInfo> windows, string name, CancellationToken ct)
    {
        foreach (WindowInfo w in windows)
        {
            WindowManager.RequestClose(w.Handle);
        }
        bool gone = await WaitForAsync(() => windows.All(w => !WindowManager.Exists(w.Handle)) ? true : (bool?)null, TimeSpan.FromSeconds(4), ct) == true;
        if (gone)
        {
            return new ActionResult(Outcome.Completed, $"Closed {name}.", $"{windows.Count} window(s) closed");
        }
        WindowInfo? fg = WindowManager.Foreground();
        return fg is not null && windows.Any(w => w.ProcessId == fg.ProcessId)
            ? new ActionResult(Outcome.Pending, $"{name} is asking about unsaved changes. Choose there.", $"close requested; prompt “{fg.Title}” is open")
            : new ActionResult(Outcome.Failed, $"{name} didn't close.", "close requested; window still present after 4 s");
    }

    private static async Task<ActionResult> TypeAsync(string text, WindowInfo? previousWindow, CancellationToken ct)
    {
        if (previousWindow is not null && WindowManager.Exists(previousWindow.Handle))
        {
            WindowManager.Focus(previousWindow.Handle);
            await Task.Delay(TimeSpan.FromMilliseconds(400), ct); // let the window take keyboard focus
        }
        WindowInfo? fg = WindowManager.Foreground();
        if (fg is null || WindowManager.IsShellWindow(fg.Handle) || fg.ProcessId == Environment.ProcessId)
        {
            return new ActionResult(Outcome.Failed, "There's nothing in front to type into.", "foreground is the desktop, taskbar or Relay");
        }
        if (previousWindow is not null && fg.Handle != previousWindow.Handle)
        {
            return new ActionResult(Outcome.Cancelled, "The window changed, so I didn't type.", $"expected “{previousWindow.Title}”, found “{fg.Title}”");
        }
        bool sent = Keyboard.TypeText(text);
        return sent
            ? new ActionResult(Outcome.Unverified, "Typed it.", $"{text.Length} characters sent to “{fg.Title}”; field contents not read back yet", fg)
            : new ActionResult(Outcome.Failed, "Windows blocked the typing.", "SendInput was blocked (higher-privilege window?)");
    }

    private static ActionResult ChangeVolume(string change)
    {
        try
        {
            switch (change)
            {
                case "up":
                case "down":
                {
                    float before = SystemVolume.GetLevel();
                    float after = SystemVolume.SetLevel(before + (change == "up" ? SystemVolume.Step : -SystemVolume.Step));
                    if (SystemVolume.GetMute() && change == "up")
                    {
                        SystemVolume.SetMute(false);
                    }
                    int pct = (int)Math.Round(after * 100);
                    return new ActionResult(Outcome.Completed, $"Volume {pct} percent.", $"level {before:0.00} → {after:0.00}");
                }
                case "mute":
                case "unmute":
                {
                    bool want = change == "mute";
                    bool now = SystemVolume.SetMute(want);
                    return now == want
                        ? new ActionResult(Outcome.Completed, want ? "Muted." : "Unmuted.", $"mute read back as {now}")
                        : new ActionResult(Outcome.Failed, "The sound setting didn't change.", $"mute read back as {now}");
                }
                default:
                    return new ActionResult(Outcome.Failed, "I don't know that volume change.", change);
            }
        }
        catch (System.Runtime.InteropServices.COMException e)
        {
            return new ActionResult(Outcome.Failed, "I couldn't reach the sound device.", e.Message);
        }
    }

    private static ActionResult PressMedia(string command)
    {
        ushort vk = command switch
        {
            "next" => Keyboard.VK_MEDIA_NEXT_TRACK,
            "previous" => Keyboard.VK_MEDIA_PREV_TRACK,
            _ => Keyboard.VK_MEDIA_PLAY_PAUSE,
        };
        return Keyboard.Tap(vk)
            ? new ActionResult(Outcome.Unverified, command switch { "next" => "Next.", "previous" => "Previous.", _ => "Play or pause." }, "media key sent; player state is not readable")
            : new ActionResult(Outcome.Failed, "Windows blocked the media key.", "SendInput failed");
    }

    // ---- matching helpers ----

    private bool Matches(string appName, WindowInfo w) =>
        core.ResolveName(appName, [w.Title, w.ProcessName], 1).FirstOrDefault()?.Score >= PossibleMatch
        || w.Title.Contains(appName, StringComparison.OrdinalIgnoreCase);

    private WindowInfo? FindWindow(string spoken) => FindWindows(spoken).FirstOrDefault();

    private List<WindowInfo> FindWindows(string spoken)
    {
        IReadOnlyList<WindowInfo> windows = WindowManager.VisibleWindows();
        if (windows.Count == 0)
        {
            return [];
        }
        // Score each window by its best of title and process name.
        var scored = windows
            .Select(w => (Window: w, Score: core.ResolveName(spoken, [w.Title, w.ProcessName], 1).FirstOrDefault()?.Score ?? 0f))
            .Where(x => x.Score >= PossibleMatch || x.Window.Title.Contains(spoken, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.Score)
            .ToList();
        if (scored.Count == 0)
        {
            return [];
        }
        int pid = scored[0].Window.ProcessId;
        return scored.Where(x => x.Window.ProcessId == pid).Select(x => x.Window).ToList();
    }

    private static string Short(WindowInfo w)
    {
        // "Untitled - Notepad" -> "Notepad"; fall back to the process name.
        string[] parts = w.Title.Split([" - ", " — ", " – "], StringSplitOptions.RemoveEmptyEntries);
        string last = parts.Length > 0 ? parts[^1].Trim() : w.ProcessName;
        return last.Length is > 0 and <= 40 ? last : w.ProcessName;
    }

    private static async Task<T?> WaitForAsync<T>(Func<T?> probe, TimeSpan timeout, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            T? value = probe();
            if (value is not null)
            {
                return value;
            }
            await Task.Delay(PollInterval, ct);
        }
        return default;
    }
}
