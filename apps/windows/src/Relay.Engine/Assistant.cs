using System.Diagnostics;
using System.Text.Json.Nodes;
using Relay.Engine.Core;
using Relay.Engine.Data;
using Relay.Engine.Execution;
using Relay.Engine.Platform;

namespace Relay.Engine;

/// <summary>One step's report, for logs and History.</summary>
public sealed record StepReport(string Description, Outcome Outcome, string Spoken, string Detail);

/// <summary>
/// The conversation loop for one utterance: plan in relay-core, policy per step, ask when
/// unsure, execute and verify, speak briefly, record everything in History. Every phase is
/// mirrored in relay-core's voice state machine so the current state is always observable.
/// </summary>
public sealed class Assistant(
    RelayCore core,
    ActionExecutor executor,
    HistoryStore history,
    Func<string, CancellationToken, Task> speak,
    Earcons earcons,
    Action<string> log,
    Func<string, CancellationToken, Task<Providers.PlannerOutcome>>? planner = null)
{
    /// <summary>Below this recognizer confidence, Relay repeats what it heard before acting.</summary>
    public const float TrustedConfidence = 0.55f;

    public Autonomy Autonomy { get; set; } = Autonomy.Assist;

    public VoiceSession Session { get; private set; } = VoiceSession.Idle;

    /// <summary>Raised when the user said "stop listening".</summary>
    public event Action? StopListeningRequested;

    /// <summary>Raised on every state change (for the palette / edge light / logs).</summary>
    public event Action<VoiceSession>? StateChanged;

    /// <summary>Raised after each step is written to History.</summary>
    public event Action<StepReport>? StepRecorded;

    /// <summary>Raised when a step starts: zero-based index, total steps, description. Drives honest progress (no invented percentages).</summary>
    public event Action<int, int, string>? StepStarted;

    /// <summary>Raised when the whole utterance is finished (spoken summary done or cancelled).</summary>
    public event Action? Finished;

    /// <summary>Handle one finalized utterance. <paramref name="ask"/> speaks a question and returns the user's reply (null on timeout).</summary>
    public async Task<IReadOnlyList<StepReport>> HandleAsync(
        string utterance,
        float confidence,
        Func<string, CancellationToken, Task<string?>> ask,
        CancellationToken ct)
    {
        var reports = new List<StepReport>();
        if (Session.State is not "listening")
        {
            Transition("activate", alwaysOn: Session.AlwaysOn);
        }
        Transition("speech_ended");
        Transition("transcript_final");

        PlanResult plan = core.Plan(utterance, isFinal: true, Autonomy);

        // Anything the offline parser couldn't fully map goes to the reasoning model, which may only
        // PROPOSE typed actions; relay-core validates and authorizes them (they arrive as a normal plan).
        if ((plan.Steps.Count == 0 || plan.Unresolved.Count > 0) && planner is not null)
        {
            Transition("need_observation");
            Transition("observation_ready"); // Understanding -> Observing -> Planning: model planning
            Providers.PlannerOutcome po = await planner(utterance, ct);
            if (po.Plan is { } mp)
            {
                foreach (string bad in mp.Rejected)
                {
                    log($"  (model proposal rejected) {bad}");
                }
                if (mp.Plan.Steps.Count == 0 && mp.Reply.Length > 0)
                {
                    bool answered = mp.Kind == "answer";
                    Record(utterance, answered ? "Answer" : "Not supported yet", answered ? Outcome.Completed : Outcome.Cancelled,
                        mp.Reply, answered ? "answered by the reasoning provider" : "the model found no supported action", 0, reports);
                    if (answered) earcons.Done(); else earcons.Error();
                    Transition("respond");
                    await FinishAsync(mp.Reply, ct);
                    return reports;
                }
                if (mp.Plan.Steps.Count > 0)
                {
                    plan = mp.Plan;
                }
            }
            else if (po.Error is not null)
            {
                log($"  (planner) {po.Error}");
            }
        }

        if (plan.Steps.Count == 0)
        {
            string unheard = plan.Unresolved.Count > 0 ? plan.Unresolved[0] : utterance;
            string say = $"Sorry, I didn't understand “{unheard}”. Try “open Notepad” or “search YouTube for music”.";
            Record(utterance, "Not understood", Outcome.Cancelled, say, "no local command matched", 0, reports);
            earcons.Error();
            Transition("respond");
            await FinishAsync(say, ct);
            return reports;
        }

        // Mis-hearing guard: if the recognizer was unsure and anything would change, read it back first.
        if (confidence < TrustedConfidence && plan.Steps.Any(s => s.Risk is not "informational"))
        {
            Transition("need_clarification");
            bool? heardRight = await AskYesNoAsync($"I heard “{utterance}”. Is that right?", ask, ct);
            Transition("clarification_answered");
            if (heardRight != true)
            {
                Record(utterance, "Not run: possibly mis-heard", Outcome.Cancelled, "Okay, say it again.", $"recognizer confidence {confidence:0.00}", 0, reports);
                Transition("respond");
                await FinishAsync("Okay, say it again.", ct);
                return reports;
            }
        }

        var spoken = new List<string>();
        WindowInfo? lastWindow = null;
        for (int i = 0; i < plan.Steps.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            PlannedStep step = plan.Steps[i];
            bool isLast = i == plan.Steps.Count - 1;

            if (step.Action is StopListening)
            {
                Record(utterance, step.Describe, Outcome.Completed, "Stopped listening.", "user request", 0, reports);
                StopListeningRequested?.Invoke();
                return reports;
            }
            if (step.Action is Stop)
            {
                Transition("interrupt");
                Transition("settle");
                return reports;
            }

            switch (step.Decision)
            {
                case Deny deny:
                    Record(utterance, step.Describe, Outcome.Cancelled, deny.Reason, "denied by policy", 0, reports);
                    spoken.Add(deny.Reason);
                    Transition(i == 0 ? "respond" : "verification_failed");
                    await FinishAsync(string.Join(" ", spoken), ct);
                    return reports;

                case Confirm confirm:
                    Transition("plan_ready", needsConfirmation: true);
                    earcons.NeedsConfirmation();
                    bool? yes = await AskYesNoAsync(confirm.Prompt, ask, ct);
                    if (yes != true)
                    {
                        Record(utterance, step.Describe, Outcome.Cancelled, "Okay, I won't.", yes is null ? "no clear answer" : "declined by user", 0, reports);
                        spoken.Add("Okay, I won't.");
                        Transition("declined");
                        await FinishAsync(string.Join(" ", spoken), ct);
                        return reports;
                    }
                    Transition("confirmed");
                    break;

                default:
                    Transition("plan_ready", needsConfirmation: false);
                    break;
            }

            StepStarted?.Invoke(i, plan.Steps.Count, step.Describe);
            var sw = Stopwatch.StartNew();
            ActionResult result = await executor.ExecuteAsync(step.Action, lastWindow, ct);
            Transition("dispatched");

            if (result.Suggestion is { } suggestion)
            {
                bool? accept = await AskYesNoAsync(result.Spoken, ask, ct);
                result = accept == true
                    ? await executor.LaunchAsync(suggestion, ct)
                    : result with { Outcome = Outcome.Cancelled, Spoken = "Okay." };
            }
            sw.Stop();

            Record(utterance, step.Describe, result.Outcome, result.Spoken, result.Detail, (int)sw.ElapsedMilliseconds, reports);
            if (!string.IsNullOrEmpty(result.Spoken))
            {
                spoken.Add(result.Spoken);
            }
            lastWindow = result.Window ?? lastWindow;

            bool failed = result.Outcome is Outcome.Failed or Outcome.Cancelled or Outcome.Pending;
            if (failed && !isLast)
            {
                spoken.Add("I stopped there.");
                earcons.Error();
                Transition("verification_failed");
                await FinishAsync(string.Join(" ", spoken), ct);
                return reports;
            }
            if (isLast)
            {
                Transition(failed ? "verification_failed" : "verified");
            }
        }

        if (plan.Unresolved.Count > 0)
        {
            spoken.Add($"I didn't understand “{plan.Unresolved[0]}”.");
        }
        earcons.Done();
        await FinishAsync(string.Join(" ", spoken), ct);
        return reports;
    }

    private static readonly string[] Yes = ["yes", "yeah", "yep", "yup", "sure", "ok", "okay", "confirm", "do it", "go ahead", "correct", "right", "that's right"];
    private static readonly string[] No = ["no", "nope", "cancel", "don't", "do not", "stop", "never mind", "nevermind", "wrong", "not now"];

    /// <summary>Yes / no with one re-ask. Null means no clear answer — treated as no by callers.</summary>
    internal static async Task<bool?> AskYesNoAsync(string question, Func<string, CancellationToken, Task<string?>> ask, CancellationToken ct)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            string? reply = await ask(attempt == 0 ? question : "Please say yes or no.", ct);
            if (reply is null)
            {
                return null;
            }
            bool? answer = ParseYesNo(reply);
            if (answer is not null)
            {
                return answer;
            }
        }
        return null;
    }

    internal static bool? ParseYesNo(string reply)
    {
        // Strip invisible characters (byte-order marks, zero-width spaces) that some inputs carry.
        string visible = new(reply.Where(c => char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).ToArray());
        string r = visible.Trim().TrimEnd('.', '!', '?').ToLowerInvariant();
        // "no" wins over "yes" when both appear ("yes, no wait") — the safe reading.
        if (No.Any(n => r == n || r.StartsWith(n + " ", StringComparison.Ordinal) || r.StartsWith(n + ",", StringComparison.Ordinal)))
        {
            return false;
        }
        if (Yes.Any(y => r == y || r.StartsWith(y + " ", StringComparison.Ordinal) || r.StartsWith(y + ",", StringComparison.Ordinal)))
        {
            return r.Contains(" no", StringComparison.Ordinal) ? null : true;
        }
        return null;
    }

    private async Task FinishAsync(string text, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            log($"relay: {text}");
            await speak(text, ct);
        }
        Transition("speech_finished");
        Transition("settle");
        Finished?.Invoke();
    }

    private void Record(string utterance, string description, Outcome outcome, string spoken, string detail, int ms, List<StepReport> reports)
    {
        history.Add(utterance, description, outcome, detail, ms);
        var report = new StepReport(description, outcome, spoken, detail);
        reports.Add(report);
        StepRecorded?.Invoke(report);
        log($"  [{outcome.ToString().ToLowerInvariant(),-10}] {description} — {detail} ({ms} ms)");
    }

    /// <summary>Advance the shared voice state machine; an invalid transition is logged, never fatal.</summary>
    public void Transition(string eventName, bool? needsConfirmation = null, bool? alwaysOn = null)
    {
        var e = new JsonObject { ["event"] = eventName };
        if (needsConfirmation is not null)
        {
            e["needs_confirmation"] = needsConfirmation;
        }
        if (alwaysOn is not null)
        {
            e["always_on"] = alwaysOn;
        }
        try
        {
            VoiceSession next = core.VoiceStep(Session, e);
            if (next != Session)
            {
                Session = next;
                StateChanged?.Invoke(next);
            }
        }
        catch (RelayCoreException ex) when (ex.Code == "invalid_transition")
        {
            log($"  (state) {ex.Message}");
        }
    }
}
