use serde::{Deserialize, Serialize};

/// One thing Relay can do. Platform adapters execute these; `relay-policy` decides whether they may.
#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(tag = "kind", rename_all = "snake_case")]
pub enum Action {
    /// Launch an installed application by its canonical name; the platform resolves it.
    OpenApp { app: String },
    /// Open a web address in the default browser. `label` is what Relay says out loud.
    OpenUrl { url: String, label: String },
    /// Search a site; `url` is already built and encoded.
    WebSearch { query: String, site: String, url: String },
    /// Bring an already-running application's window to the front.
    SwitchTo { app: String },
    /// Ask an application to close gracefully (it may still prompt to save).
    CloseApp { app: String },
    /// Close whichever window is in the foreground.
    CloseActiveWindow,
    /// Type text into the focused field. Never presses Enter.
    TypeText { text: String },
    Volume { change: VolumeChange },
    Media { command: MediaCommand },
    TellTime,
    TellDate,
    /// A general question for a reasoning provider (local or BYOK).
    Ask { question: String },
    /// Stop speaking / cancel what is in progress.
    Stop,
    /// Turn always-on listening off.
    StopListening,

    // ---- Acting inside apps, on what is on screen (the screen agent). `target` is the element's
    // number in the platform's current screen snapshot; `label` and `role` are filled in by the
    // platform from that snapshot (never taken from a model), so policy judges the real element.
    /// Press an on-screen element.
    Tap { target: u32, label: String, role: String },
    /// Press and hold an on-screen element.
    LongPress { target: u32, label: String, role: String },
    /// Replace the text of a specific field.
    SetText { target: u32, label: String, role: String, text: String },
    /// Scroll the screen, or one scrollable element when `target` is given.
    Scroll { direction: ScrollDirection, target: Option<u32> },
    /// Press an element named by the user ("tap switch camera"); the platform finds it on screen.
    TapLabel { label: String },
    /// Go back one screen.
    Back,
    /// Go to the home screen / desktop.
    Home,
    /// Press a key in the app in front.
    PressKey { key: Key },
    /// Say what is on screen and what can be done there.
    DescribeScreen,
    /// Open a new message to `to` with `text` already written, WITHOUT sending it: the platform
    /// opens the default SMS or email app; sending is a separate press of its Send button.
    ComposeMessage { channel: Channel, to: String, text: String },
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Channel {
    Sms,
    Email,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum ScrollDirection {
    Up,
    Down,
    Left,
    Right,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Key {
    Enter,
    Tab,
    Escape,
    Space,
    Up,
    Down,
    Left,
    Right,
}

impl Action {
    /// Short, plain description used for spoken read-backs and the History list.
    #[must_use]
    pub fn describe(&self) -> String {
        match self {
            Action::OpenApp { app } => format!("Open {app}"),
            Action::OpenUrl { label, .. } => format!("Open {label}"),
            Action::WebSearch { query, site, .. } => format!("Search {site} for \u{201c}{query}\u{201d}"),
            Action::SwitchTo { app } => format!("Switch to {app}"),
            Action::CloseApp { app } => format!("Close {app}"),
            Action::CloseActiveWindow => "Close the window in front".to_string(),
            Action::TypeText { text } => format!("Type \u{201c}{text}\u{201d}"),
            Action::Volume { change } => match change {
                VolumeChange::Up => "Turn the volume up",
                VolumeChange::Down => "Turn the volume down",
                VolumeChange::Mute => "Mute",
                VolumeChange::Unmute => "Unmute",
            }
            .to_string(),
            Action::Media { command } => match command {
                MediaCommand::PlayPause => "Play or pause",
                MediaCommand::Next => "Next track",
                MediaCommand::Previous => "Previous track",
            }
            .to_string(),
            Action::TellTime => "Tell the time".to_string(),
            Action::TellDate => "Tell the date".to_string(),
            Action::Ask { question } => format!("Answer \u{201c}{question}\u{201d}"),
            Action::Stop => "Stop".to_string(),
            Action::StopListening => "Stop listening".to_string(),
            Action::Tap { label, .. } => format!("Press \u{201c}{label}\u{201d}"),
            Action::LongPress { label, .. } => format!("Press and hold \u{201c}{label}\u{201d}"),
            Action::SetText { label, text, .. } => format!("Fill \u{201c}{label}\u{201d} with \u{201c}{text}\u{201d}"),
            Action::Scroll { direction, .. } => format!("Scroll {}", match direction {
                ScrollDirection::Up => "up",
                ScrollDirection::Down => "down",
                ScrollDirection::Left => "left",
                ScrollDirection::Right => "right",
            }),
            Action::TapLabel { label } => format!("Press \u{201c}{label}\u{201d}"),
            Action::Back => "Go back".to_string(),
            Action::Home => "Go to the home screen".to_string(),
            Action::PressKey { key } => format!("Press {}", match key {
                Key::Enter => "Enter",
                Key::Tab => "Tab",
                Key::Escape => "Escape",
                Key::Space => "Space",
                Key::Up => "the up arrow",
                Key::Down => "the down arrow",
                Key::Left => "the left arrow",
                Key::Right => "the right arrow",
            }),
            Action::DescribeScreen => "Describe the screen".to_string(),
            Action::ComposeMessage { channel, to, text } => format!(
                "Write {} to {to}: \u{201c}{text}\u{201d}",
                match channel {
                    Channel::Sms => "a text",
                    Channel::Email => "an email",
                }
            ),
        }
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum VolumeChange {
    Up,
    Down,
    Mute,
    Unmute,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum MediaCommand {
    PlayPause,
    Next,
    Previous,
}

/// The result of parsing one utterance.
#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
pub struct Plan {
    /// The utterance as received.
    pub utterance: String,
    /// Actions in the order they should run.
    pub steps: Vec<Action>,
    /// Clauses that could not be mapped to an action, verbatim. Never guessed.
    pub unresolved: Vec<String>,
}

impl Plan {
    /// True when every clause was understood.
    #[must_use]
    pub fn is_complete(&self) -> bool {
        self.unresolved.is_empty() && !self.steps.is_empty()
    }
}
