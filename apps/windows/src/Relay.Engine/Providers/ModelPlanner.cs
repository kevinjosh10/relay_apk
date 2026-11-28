using System.Text.Json;
using System.Text.Json.Nodes;
using Relay.Engine.Core;
using Relay.Engine.Platform;

namespace Relay.Engine.Providers;

/// <summary>Result of asking the model to plan: a validated plan, or why there isn't one.</summary>
public sealed record PlannerOutcome(ModelPlan? Plan, string? Error);

/// <summary>
/// Turns any request the offline parser couldn't map into Relay actions, using the configured
/// reasoning provider. The model only PROPOSES actions in Relay's typed schema; relay-core
/// validates every field and applies policy before anything runs (ADR-0003, SECURITY_MODEL T2).
/// Only the request, installed app names and the local time are sent — never window titles,
/// screen content or keys.
/// </summary>
public sealed class ModelPlanner(ReasoningService reasoning, RelayCore core, AppCatalog apps)
{
    private const string System = """
        You turn a person's spoken request into actions for Relay, a voice assistant on their Windows PC.
        Reply with ONE JSON object and nothing else:
        {"type": "actions" | "answer" | "unsupported", "actions": [ ... ], "reply": "..."}

        type "actions": the request can be done with the actions below. "reply" is empty.
        type "answer": the request is a question; "actions" is []; "reply" answers in at most two short spoken sentences, plain text.
        type "unsupported": it needs something not in the list; "actions" is []; "reply" says in one short sentence what you can't do yet.

        Allowed actions (use these exact shapes):
        {"kind":"open_app","app":"<exact name from the installed apps list>"}
        {"kind":"switch_to","app":"<app name>"}
        {"kind":"close_app","app":"<app name>"}
        {"kind":"close_active_window"}
        {"kind":"open_url","url":"https://...","label":"<short name to say>"}
        {"kind":"web_search","query":"...","site":"Google","url":"https://www.google.com/search?q=<url-encoded query>"}
          other search urls: YouTube https://www.youtube.com/results?search_query=..., Wikipedia https://en.wikipedia.org/w/index.php?search=...,
          Google Maps https://www.google.com/maps/search/..., Amazon https://www.amazon.in/s?k=..., GitHub https://github.com/search?q=...
        {"kind":"type_text","text":"..."}   (types into the window in front; never presses Enter)
        {"kind":"volume","change":"up"|"down"|"mute"|"unmute"}
        {"kind":"media","command":"play_pause"|"next"|"previous"}
        {"kind":"tell_time"}
        {"kind":"tell_date"}

        Rules: use only app names from the installed list; never invent apps or file paths; only https web addresses;
        to type into an app, open it first, then type_text; keep the user's words exact when typing;
        several actions run in order. Do not add explanations outside the JSON.
        """;

    public bool IsAvailable => reasoning.IsConfigured(out _);

    public async Task<PlannerOutcome> PlanAsync(string utterance, Autonomy autonomy, CancellationToken ct)
    {
        if (!reasoning.IsConfigured(out string why))
        {
            return new PlannerOutcome(null, why);
        }
        string appList = string.Join(", ", apps.Apps.Select(a => a.Name).Take(400));
        string user = $"Installed apps: {appList}\nLocal time: {DateTime.Now:dddd d MMMM yyyy, HH:mm}\nRequest: {utterance}";
        ProviderResult r = await reasoning.ChatAsync(System, user, 700, ct);
        if (!r.Ok)
        {
            return new PlannerOutcome(null, r.Message);
        }
        JsonObject? reply = ExtractJson(r.Message);
        if (reply is null)
        {
            return new PlannerOutcome(null, "The reasoning model didn't reply in the expected format.");
        }
        string type = reply["type"]?.GetValue<string>() ?? "actions";
        string text = reply["reply"]?.GetValue<string>()?.Trim() ?? string.Empty;
        JsonArray proposed = reply["actions"] is JsonArray a ? (JsonArray)a.DeepClone() : [];

        DecideResult decided = core.Decide(proposed, isFinal: true, autonomy);
        var plan = new PlanResult(utterance, decided.Steps, [], decided.NeedsConfirmation);
        return new PlannerOutcome(new ModelPlan(plan, type == "actions" ? string.Empty : text, decided.Rejected) { Kind = type }, null);
    }

    /// <summary>Models sometimes wrap JSON in code fences or add a sentence; take the outermost object.</summary>
    internal static JsonObject? ExtractJson(string text)
    {
        int start = text.IndexOf('{');
        int end = text.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return null;
        }
        try
        {
            return JsonNode.Parse(text[start..(end + 1)]) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
