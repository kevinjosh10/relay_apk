using System.Text.Json.Serialization;

namespace Relay.Engine.Core;

// Managed mirrors of relay-core's JSON (core/intent/src/model.rs, core/execution-policy, core/voice).
// Property names map to snake_case through RelayCore.Json.

public enum Autonomy { Guide, Assist, Delegate }

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(OpenApp), "open_app")]
[JsonDerivedType(typeof(OpenUrl), "open_url")]
[JsonDerivedType(typeof(WebSearch), "web_search")]
[JsonDerivedType(typeof(SwitchTo), "switch_to")]
[JsonDerivedType(typeof(CloseApp), "close_app")]
[JsonDerivedType(typeof(CloseActiveWindow), "close_active_window")]
[JsonDerivedType(typeof(TypeText), "type_text")]
[JsonDerivedType(typeof(Volume), "volume")]
[JsonDerivedType(typeof(Media), "media")]
[JsonDerivedType(typeof(TellTime), "tell_time")]
[JsonDerivedType(typeof(TellDate), "tell_date")]
[JsonDerivedType(typeof(Ask), "ask")]
[JsonDerivedType(typeof(Stop), "stop")]
[JsonDerivedType(typeof(StopListening), "stop_listening")]
[JsonDerivedType(typeof(Tap), "tap")]
[JsonDerivedType(typeof(LongPress), "long_press")]
[JsonDerivedType(typeof(SetText), "set_text")]
[JsonDerivedType(typeof(Scroll), "scroll")]
[JsonDerivedType(typeof(TapLabel), "tap_label")]
[JsonDerivedType(typeof(Back), "back")]
[JsonDerivedType(typeof(Home), "home")]
[JsonDerivedType(typeof(PressKey), "press_key")]
[JsonDerivedType(typeof(DescribeScreen), "describe_screen")]
[JsonDerivedType(typeof(ComposeMessage), "compose_message")]
public abstract record RelayAction;

public sealed record OpenApp(string App) : RelayAction;
public sealed record OpenUrl(string Url, string Label) : RelayAction;
public sealed record WebSearch(string Query, string Site, string Url) : RelayAction;
public sealed record SwitchTo(string App) : RelayAction;
public sealed record CloseApp(string App) : RelayAction;
public sealed record CloseActiveWindow : RelayAction;
public sealed record TypeText(string Text) : RelayAction;
public sealed record Volume(string Change) : RelayAction;
public sealed record Media(string Command) : RelayAction;
public sealed record TellTime : RelayAction;
public sealed record TellDate : RelayAction;
public sealed record Ask(string Question) : RelayAction;
public sealed record Stop : RelayAction;
public sealed record StopListening : RelayAction;

// Acting on what is on screen (the screen agent). Label and Role always come from the platform's
// screen snapshot, never from a model, so policy judges the real element.
public sealed record Tap(int Target, string Label, string Role) : RelayAction;
public sealed record LongPress(int Target, string Label, string Role) : RelayAction;
public sealed record SetText(int Target, string Label, string Role, string Text) : RelayAction;
public sealed record Scroll(string Direction, int? Target) : RelayAction;
public sealed record TapLabel(string Label) : RelayAction;
public sealed record Back : RelayAction;
public sealed record Home : RelayAction;
public sealed record PressKey(string Key) : RelayAction;
public sealed record DescribeScreen : RelayAction;
/// <summary>Opens a draft (sms or email) with the text written; sending is a separate, confirmed press.</summary>
public sealed record ComposeMessage(string Channel, string To, string Text) : RelayAction;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "decision")]
[JsonDerivedType(typeof(Allow), "allow")]
[JsonDerivedType(typeof(Confirm), "confirm")]
[JsonDerivedType(typeof(Deny), "deny")]
public abstract record Decision;

public sealed record Allow : Decision;
public sealed record Confirm(string Prompt) : Decision;
public sealed record Deny(string Reason) : Decision;

public sealed record PlannedStep(RelayAction Action, string Describe, string Risk, Decision Decision);

public sealed record PlanResult(string Utterance, IReadOnlyList<PlannedStep> Steps, IReadOnlyList<string> Unresolved, bool NeedsConfirmation);

public sealed record NameMatch(string Candidate, float Score);

/// <summary>Model-proposed actions after relay-core validation and policy. <c>Rejected</c> lists proposals that were not valid actions at all.</summary>
public sealed record DecideResult(IReadOnlyList<PlannedStep> Steps, IReadOnlyList<string> Rejected, bool NeedsConfirmation);

/// <summary>A plan that came from a reasoning model (already validated and authorized locally) plus its spoken reply.</summary>
public sealed record ModelPlan(PlanResult Plan, string Reply, IReadOnlyList<string> Rejected)
{
    /// <summary>"actions", "answer" or "unsupported", as the model classified the request.</summary>
    public string Kind { get; init; } = "actions";
}

public sealed record VoiceSession(string State, bool AlwaysOn)
{
    public static VoiceSession Idle { get; } = new("idle", false);
}
