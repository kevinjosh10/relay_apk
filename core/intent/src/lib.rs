//! Deterministic, offline intent parsing for Relay's local commands.
//!
//! Turns a finalized utterance such as "open yt and go to shorts" into an ordered list of
//! typed [`Action`]s. No model, no network: this is what keeps Relay useful with no API key
//! and no internet (ADR-0002). Anything it cannot map is returned as `unresolved` so the
//! caller can ask a clarifying question or hand it to a reasoning provider — it never guesses.

mod catalog;
mod model;
mod parse;
mod resolve;
mod text;
mod validate;

pub use catalog::{Site, SITES};
pub use model::{Action, Channel, Key, MediaCommand, Plan, ScrollDirection, VolumeChange};
pub use parse::parse;
pub use resolve::{resolve_name, NameMatch};
pub use validate::{is_known_site, is_risky_label, normalize_proposal, validate, MAX_PROPOSED_ACTIONS, UI_ROLES};
