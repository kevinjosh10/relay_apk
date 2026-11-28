//! Deterministic authorization (SECURITY_MODEL.md, ADR-0003).
//!
//! Every proposed [`Action`] — from the local parser or from a model — passes through
//! [`decide`] before anything runs. The rules are fixed code, not model output:
//! * a partial transcript never authorizes anything except stopping;
//! * Guide mode never acts, it only answers;
//! * consequential actions always need an explicit confirmation, at every autonomy level.

use relay_intent::{is_known_site, is_risky_label, Action, Key};
use serde::{Deserialize, Serialize};

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize, Default)]
#[serde(rename_all = "snake_case")]
pub enum Autonomy {
    /// Explains and guides; takes no actions.
    Guide,
    /// Performs safe and reversible actions; confirms consequential ones.
    #[default]
    Assist,
    /// Like Assist, plus pre-authorized workflows within their grants (Phase 6).
    Delegate,
}

/// How much an action can affect the user if it goes wrong. Ordered from least to most.
#[derive(Debug, Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Risk {
    /// Changes nothing (telling the time, answering, stopping).
    Informational,
    /// Changes what is on screen but loses nothing (opening, switching, searching, volume).
    Safe,
    /// Changes content but can be undone by the user (typing into a field).
    Reversible,
    /// Can lose work or affect others (closing apps; later: sending, paying, deleting).
    Consequential,
}

#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(tag = "decision", rename_all = "snake_case")]
pub enum Decision {
    Allow,
    /// Ask the user first; `prompt` is the read-back to speak.
    Confirm { prompt: String },
    /// Do not run; `reason` is what to tell the user.
    Deny { reason: String },
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
pub struct PolicyContext {
    pub autonomy: Autonomy,
    /// True only for a finalized utterance (never for partial/interim transcripts).
    pub transcript_final: bool,
}

/// Risk class of an action. Exhaustive on purpose: a new action must be classified here.
#[must_use]
pub fn risk_of(action: &Action) -> Risk {
    match action {
        Action::TellTime
        | Action::TellDate
        | Action::Ask { .. }
        | Action::Stop
        | Action::StopListening
        | Action::DescribeScreen => Risk::Informational,
        // Pressing something on screen: judged by the element's real label.
        Action::Tap { label, .. } | Action::LongPress { label, .. } | Action::TapLabel { label } => {
            if is_risky_label(label) {
                Risk::Consequential
            } else {
                Risk::Safe
            }
        }
        // Drafting only: nothing is sent until the user confirms pressing Send.
        Action::Scroll { .. } | Action::Back | Action::Home | Action::ComposeMessage { .. } => Risk::Safe,
        Action::PressKey { key } => match key {
            // Enter often sends or submits whatever is in front.
            Key::Enter => Risk::Reversible,
            _ => Risk::Safe,
        },
        Action::SetText { .. } => Risk::Reversible,
        Action::OpenApp { .. }
        | Action::OpenUrl { .. }
        | Action::WebSearch { .. }
        | Action::SwitchTo { .. }
        | Action::Volume { .. }
        | Action::Media { .. } => Risk::Safe,
        Action::TypeText { .. } => Risk::Reversible,
        Action::CloseApp { .. } | Action::CloseActiveWindow => Risk::Consequential,
    }
}

/// Decide whether `action` may run now.
#[must_use]
pub fn decide(action: &Action, ctx: &PolicyContext) -> Decision {
    // Stopping must always work, immediately, even mid-sentence.
    if matches!(action, Action::Stop | Action::StopListening) {
        return Decision::Allow;
    }
    if !ctx.transcript_final {
        return Decision::Deny { reason: "I'll act once you've finished speaking.".to_string() };
    }
    let risk = risk_of(action);
    if ctx.autonomy == Autonomy::Guide && risk > Risk::Informational {
        return Decision::Deny {
            reason: format!("You're in Guide mode, so I won't do that myself. {}.", guide_hint(action)),
        };
    }
    match risk {
        Risk::Informational | Risk::Safe | Risk::Reversible => Decision::Allow,
        Risk::Consequential => Decision::Confirm { prompt: confirm_prompt(action) },
    }
}

/// Decide for an action a reasoning model PROPOSED (untrusted). Same rules as [`decide`], plus:
/// anything that changes content or can lose work needs explicit confirmation showing exactly
/// what will happen; a model must never type or close things on its own.
#[must_use]
pub fn decide_proposed(action: &Action, ctx: &PolicyContext) -> Decision {
    // Text the user cannot fully hear and check before it is typed is never typed.
    if let Action::TypeText { text } | Action::SetText { text, .. } = action {
        if text.chars().count() > MAX_CONFIRMABLE_TEXT {
            return Decision::Deny {
                reason: format!("That's more than {MAX_CONFIRMABLE_TEXT} characters, too long to read back before typing."),
            };
        }
    }
    match decide(action, ctx) {
        Decision::Allow if risk_of(action) >= Risk::Reversible => Decision::Confirm { prompt: proposed_prompt(action) },
        // A page outside Relay's known sites: say the real host and ask first.
        Decision::Allow => match action {
            Action::OpenUrl { url, label } if !is_known_site(url) => {
                Decision::Confirm { prompt: format!("Open the website {label}?") }
            }
            _ => Decision::Allow,
        },
        other => other,
    }
}

/// Longest model-proposed text that is typed (after a full read-back).
pub const MAX_CONFIRMABLE_TEXT: usize = 160;

fn proposed_prompt(action: &Action) -> String {
    match action {
        // Every character is shown; line breaks are made visible.
        Action::TypeText { text } => format!("Type this: \u{201c}{}\u{201d}?", text.replace('\n', " \u{23ce} ")),
        Action::SetText { label, text, .. } => {
            format!("Fill \u{201c}{label}\u{201d} with \u{201c}{}\u{201d}?", text.replace('\n', " \u{23ce} "))
        }
        Action::PressKey { key: Key::Enter } => "Press Enter? It may send or submit what's in front.".to_string(),
        other => confirm_prompt(other),
    }
}

fn confirm_prompt(action: &Action) -> String {
    match action {
        Action::CloseApp { app } => format!("Close {app}? If anything is unsaved, it will ask you first."),
        Action::CloseActiveWindow => "Close the window in front? If anything is unsaved, it will ask you first.".to_string(),
        Action::Tap { label, .. } | Action::TapLabel { label } => format!("Press \u{201c}{label}\u{201d}? That may send, pay, delete or change something."),
        Action::LongPress { label, .. } => format!("Press and hold \u{201c}{label}\u{201d}? That may change something."),
        other => format!("{}?", other.describe()),
    }
}

fn guide_hint(action: &Action) -> String {
    match action {
        Action::OpenApp { app } => format!("To open {app}, press the Windows key, type {app}, then press Enter"),
        Action::SwitchTo { .. } => "To switch windows, hold Alt and press Tab".to_string(),
        Action::CloseActiveWindow | Action::CloseApp { .. } => "To close the window in front, press Alt and F4".to_string(),
        _ => format!("Here is what I would do: {}", action.describe()),
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use relay_intent::VolumeChange;

    const ASSIST_FINAL: PolicyContext = PolicyContext { autonomy: Autonomy::Assist, transcript_final: true };

    #[test]
    fn partial_transcripts_never_authorize_actions() {
        let ctx = PolicyContext { autonomy: Autonomy::Delegate, transcript_final: false };
        for a in [
            Action::OpenApp { app: "Notepad".into() },
            Action::TypeText { text: "hi".into() },
            Action::CloseActiveWindow,
            Action::TellTime,
        ] {
            assert!(matches!(decide(&a, &ctx), Decision::Deny { .. }), "{a:?}");
        }
    }

    #[test]
    fn stop_always_works_even_mid_sentence() {
        let ctx = PolicyContext { autonomy: Autonomy::Guide, transcript_final: false };
        assert_eq!(decide(&Action::Stop, &ctx), Decision::Allow);
        assert_eq!(decide(&Action::StopListening, &ctx), Decision::Allow);
    }

    #[test]
    fn closing_needs_confirmation_at_every_autonomy_level() {
        for autonomy in [Autonomy::Assist, Autonomy::Delegate] {
            let ctx = PolicyContext { autonomy, transcript_final: true };
            assert!(matches!(decide(&Action::CloseApp { app: "Word".into() }, &ctx), Decision::Confirm { .. }));
        }
    }

    #[test]
    fn safe_and_reversible_run_in_assist() {
        assert_eq!(decide(&Action::OpenApp { app: "Notepad".into() }, &ASSIST_FINAL), Decision::Allow);
        assert_eq!(decide(&Action::TypeText { text: "hello".into() }, &ASSIST_FINAL), Decision::Allow);
        assert_eq!(decide(&Action::Volume { change: VolumeChange::Up }, &ASSIST_FINAL), Decision::Allow);
    }

    #[test]
    fn guide_mode_answers_but_does_not_act() {
        let ctx = PolicyContext { autonomy: Autonomy::Guide, transcript_final: true };
        assert_eq!(decide(&Action::TellTime, &ctx), Decision::Allow);
        match decide(&Action::OpenApp { app: "Notepad".into() }, &ctx) {
            Decision::Deny { reason } => assert!(reason.contains("Windows key"), "{reason}"),
            other => panic!("expected deny, got {other:?}"),
        }
    }

    #[test]
    fn model_proposed_typing_always_needs_confirmation_with_the_exact_text() {
        let typed = Action::TypeText { text: "Dear team, running late".into() };
        assert_eq!(decide(&typed, &ASSIST_FINAL), Decision::Allow);
        match decide_proposed(&typed, &ASSIST_FINAL) {
            Decision::Confirm { prompt } => assert!(prompt.contains("Dear team, running late"), "{prompt}"),
            other => panic!("{other:?}"),
        }
        assert_eq!(decide_proposed(&Action::OpenApp { app: "Calculator".into() }, &ASSIST_FINAL), Decision::Allow);
    }

    #[test]
    fn model_text_too_long_to_read_back_is_refused() {
        let long = Action::TypeText { text: "x".repeat(MAX_CONFIRMABLE_TEXT + 1) };
        assert!(matches!(decide_proposed(&long, &ASSIST_FINAL), Decision::Deny { .. }));
        match decide_proposed(&Action::TypeText { text: "a\nb".into() }, &ASSIST_FINAL) {
            Decision::Confirm { prompt } => assert!(prompt.contains('\u{23ce}'), "{prompt}"),
            other => panic!("{other:?}"),
        }
    }

    #[test]
    fn model_proposed_unknown_sites_need_confirmation() {
        let unknown = Action::OpenUrl { url: "https://example.org/".into(), label: "example.org".into() };
        assert!(matches!(decide_proposed(&unknown, &ASSIST_FINAL), Decision::Confirm { .. }));
        let known = Action::OpenUrl { url: "https://www.youtube.com/".into(), label: "youtube.com".into() };
        assert_eq!(decide_proposed(&known, &ASSIST_FINAL), Decision::Allow);
    }

    #[test]
    fn pressing_risky_buttons_always_needs_confirmation() {
        for label in ["Send", "Pay \u{20b9}499", "Delete chat", "Place order", "Sign out", "Transfer money", "Uninstall"] {
            let tap = Action::Tap { target: 3, label: label.into(), role: "button".into() };
            assert!(matches!(decide(&tap, &ASSIST_FINAL), Decision::Confirm { .. }), "{label}");
            assert!(matches!(decide_proposed(&tap, &ASSIST_FINAL), Decision::Confirm { .. }), "{label}");
        }
        for label in ["Switch to front camera", "Settings", "Shorts", "Next photo", "Search", "555-1003, Can you send me the address?"] {
            let tap = Action::Tap { target: 3, label: label.into(), role: "button".into() };
            assert_eq!(decide_proposed(&tap, &ASSIST_FINAL), Decision::Allow, "{label}");
        }
    }

    #[test]
    fn model_filled_fields_are_read_back_and_enter_is_confirmed() {
        let fill = Action::SetText { target: 2, label: "Message".into(), role: "field".into(), text: "on my way".into() };
        match decide_proposed(&fill, &ASSIST_FINAL) {
            Decision::Confirm { prompt } => assert!(prompt.contains("on my way") && prompt.contains("Message"), "{prompt}"),
            other => panic!("{other:?}"),
        }
        assert!(matches!(decide_proposed(&Action::PressKey { key: Key::Enter }, &ASSIST_FINAL), Decision::Confirm { .. }));
        assert_eq!(decide_proposed(&Action::PressKey { key: Key::Escape }, &ASSIST_FINAL), Decision::Allow);
        assert_eq!(decide_proposed(&Action::Back, &ASSIST_FINAL), Decision::Allow);
    }

    #[test]
    fn guide_mode_does_not_press_anything() {
        let ctx = PolicyContext { autonomy: Autonomy::Guide, transcript_final: true };
        let tap = Action::Tap { target: 1, label: "Settings".into(), role: "button".into() };
        assert!(matches!(decide(&tap, &ctx), Decision::Deny { .. }));
        assert_eq!(decide(&Action::DescribeScreen, &ctx), Decision::Allow);
    }

    #[test]
    fn risk_is_ordered() {
        assert!(Risk::Consequential > Risk::Reversible && Risk::Reversible > Risk::Safe);
    }
}
