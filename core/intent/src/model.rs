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
