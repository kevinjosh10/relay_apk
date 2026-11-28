//! The voice session state machine (PRODUCT_SPEC §16).
//!
//! Pure and deterministic: `step(session, event) -> session`. Platforms own audio, speech
//! engines and timers; they report events here and render the resulting state (earcons,
//! palette, edge light). Two guarantees matter most for UX and safety:
//! * **Interrupt works from every active state** and always lands in `Interrupted`, which the
//!   platform treats as "stop talking now and cancel anything not yet dispatched".
//! * **Always-on** sessions return to `Listening` after each exchange instead of `Idle`, until
//!   the user toggles them off (`Deactivate`).

use serde::{Deserialize, Serialize};
use thiserror::Error;

#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum State {
    Idle,
    Listening,
    Transcribing,
    Understanding,
    Observing,
    Clarifying,
    Planning,
    AwaitingAuthorization,
    Executing,
    Verifying,
    Speaking,
    Interrupted,
    Recovering,
    Completed,
    Failed,
}

impl State {
    pub const ALL: [State; 15] = [
        State::Idle,
        State::Listening,
        State::Transcribing,
        State::Understanding,
        State::Observing,
        State::Clarifying,
        State::Planning,
        State::AwaitingAuthorization,
        State::Executing,
        State::Verifying,
        State::Speaking,
        State::Interrupted,
        State::Recovering,
        State::Completed,
        State::Failed,
    ];

    /// States in which the user is mid-exchange and an interrupt has something to stop.
    #[must_use]
    pub fn is_active(self) -> bool {
        !matches!(self, State::Idle | State::Interrupted | State::Completed | State::Failed)
    }
}

#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(tag = "event", rename_all = "snake_case")]
pub enum Event {
    /// Hotkey / volume-key gesture / button. `always_on` keeps listening between exchanges.
    Activate { always_on: bool },
    /// Always-on toggled off (same gesture again). Cancels anything in progress.
    Deactivate,
    SpeechEnded,
    TranscriptFinal,
    /// Nothing intelligible was heard.
    TranscriptEmpty,
    NeedObservation,
    ObservationReady,
    NeedClarification,
    ClarificationAnswered,
    /// A plan exists; `needs_confirmation` comes from relay-policy.
    PlanReady { needs_confirmation: bool },
    /// Informational answer with nothing to execute (time, a question).
    Respond,
    Confirmed,
    Declined,
    Dispatched,
    Verified,
    VerificationFailed,
    SpeechFinished,
    /// Settle after Completed or Interrupted.
    Settle,
    /// Barge-in, Stop command, Escape key.
    Interrupt,
    Error,
    Recover,
    Recovered,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
pub struct Session {
    pub state: State,
    pub always_on: bool,
}

impl Default for Session {
    fn default() -> Self {
        Self { state: State::Idle, always_on: false }
    }
}

#[derive(Debug, Clone, PartialEq, Eq, Error)]
#[error("event {event:?} is not valid in state {state:?}")]
pub struct TransitionError {
    pub state: State,
    pub event: Event,
}

impl Session {
    fn rest(self) -> State {
        if self.always_on {
            State::Listening
        } else {
            State::Idle
        }
    }

    fn to(self, state: State) -> Result<Session, TransitionError> {
        Ok(Session { state, ..self })
    }
}

/// Apply one event. Invalid combinations are errors, never silently ignored.
pub fn step(session: Session, event: &Event) -> Result<Session, TransitionError> {
    use Event as E;
    use State as S;
    let invalid = || Err(TransitionError { state: session.state, event: event.clone() });

    // Events valid from (almost) anywhere.
    match event {
        E::Deactivate => return Ok(Session { state: S::Idle, always_on: false }),
        E::Interrupt => {
            return if session.state.is_active() { session.to(S::Interrupted) } else { Ok(session) };
        }
        E::Error if session.state != S::Idle => return session.to(S::Failed),
        _ => {}
    }

    match (session.state, event) {
        (S::Idle | S::Interrupted | S::Completed | S::Failed, E::Activate { always_on }) => {
            Ok(Session { state: S::Listening, always_on: *always_on || session.always_on })
        }
        (S::Listening, E::SpeechEnded) => session.to(S::Transcribing),
        (S::Transcribing, E::TranscriptFinal) => session.to(S::Understanding),
        (S::Transcribing, E::TranscriptEmpty) => session.to(session.rest()),
        (S::Understanding, E::NeedObservation) => session.to(S::Observing),
        (S::Observing, E::ObservationReady) => session.to(S::Planning),
        (S::Understanding | S::Planning, E::NeedClarification) => session.to(S::Clarifying),
        (S::Clarifying, E::ClarificationAnswered) => session.to(S::Understanding),
        // From Verifying: the next step of a multi-step plan.
        (S::Understanding | S::Planning | S::Verifying, E::PlanReady { needs_confirmation }) => {
            session.to(if *needs_confirmation { S::AwaitingAuthorization } else { S::Executing })
        }
        (S::Understanding | S::Planning, E::Respond) => session.to(S::Speaking),
        (S::AwaitingAuthorization, E::Confirmed) => session.to(S::Executing),
        (S::AwaitingAuthorization, E::Declined) => session.to(S::Speaking),
        (S::Executing, E::Dispatched) => session.to(S::Verifying),
        (S::Verifying, E::Verified | E::VerificationFailed) => session.to(S::Speaking),
        (S::Speaking, E::SpeechFinished) => session.to(S::Completed),
        (S::Completed | S::Interrupted, E::Settle) => session.to(session.rest()),
        (S::Failed, E::Recover) => session.to(S::Recovering),
        (S::Recovering, E::Recovered) => session.to(session.rest()),
        _ => invalid(),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn run(mut s: Session, events: &[Event]) -> Session {
        for e in events {
            s = step(s, e).unwrap_or_else(|err| panic!("{err}"));
        }
        s
    }

    #[test]
    fn simple_command_round_trip() {
        let s = run(
            Session::default(),
            &[
                Event::Activate { always_on: false },
                Event::SpeechEnded,
                Event::TranscriptFinal,
                Event::PlanReady { needs_confirmation: false },
                Event::Dispatched,
                Event::Verified,
                Event::SpeechFinished,
                Event::Settle,
            ],
        );
        assert_eq!(s.state, State::Idle);
    }

    #[test]
    fn confirmation_path() {
        let s = run(
            Session::default(),
            &[
                Event::Activate { always_on: false },
                Event::SpeechEnded,
                Event::TranscriptFinal,
                Event::PlanReady { needs_confirmation: true },
            ],
        );
        assert_eq!(s.state, State::AwaitingAuthorization);
        assert_eq!(step(s, &Event::Declined).map(|s| s.state), Ok(State::Speaking));
        assert_eq!(step(s, &Event::Confirmed).map(|s| s.state), Ok(State::Executing));
    }

    #[test]
    fn multi_step_plan_loops_through_execution() {
        let s = run(
            Session::default(),
            &[
                Event::Activate { always_on: false },
                Event::SpeechEnded,
                Event::TranscriptFinal,
                Event::PlanReady { needs_confirmation: false },
                Event::Dispatched,
                Event::PlanReady { needs_confirmation: true },
                Event::Confirmed,
                Event::Dispatched,
                Event::Verified,
            ],
        );
        assert_eq!(s.state, State::Speaking);
    }

    #[test]
    fn interrupt_lands_in_interrupted_from_every_active_state() {
        for state in State::ALL.into_iter().filter(|s| s.is_active()) {
            let s = Session { state, always_on: false };
            assert_eq!(step(s, &Event::Interrupt).map(|s| s.state), Ok(State::Interrupted), "{state:?}");
        }
    }

    #[test]
    fn interrupt_when_idle_is_harmless() {
        assert_eq!(step(Session::default(), &Event::Interrupt), Ok(Session::default()));
    }

    #[test]
    fn always_on_returns_to_listening() {
        let s = run(
            Session::default(),
            &[
                Event::Activate { always_on: true },
                Event::SpeechEnded,
                Event::TranscriptFinal,
                Event::Respond,
                Event::SpeechFinished,
                Event::Settle,
            ],
        );
        assert_eq!(s, Session { state: State::Listening, always_on: true });
        assert_eq!(step(s, &Event::Deactivate), Ok(Session::default()));
    }

    #[test]
    fn silence_goes_back_to_rest() {
        let heard_nothing = |always_on| {
            run(Session::default(), &[Event::Activate { always_on }, Event::SpeechEnded, Event::TranscriptEmpty]).state
        };
        assert_eq!(heard_nothing(false), State::Idle);
        assert_eq!(heard_nothing(true), State::Listening);
    }

    #[test]
    fn cannot_execute_without_a_plan() {
        let listening = Session { state: State::Listening, always_on: false };
        assert!(step(listening, &Event::Confirmed).is_err());
        assert!(step(listening, &Event::Dispatched).is_err());
    }

    #[test]
    fn failure_and_recovery() {
        let s = run(
            Session { state: State::Executing, always_on: true },
            &[Event::Error, Event::Recover, Event::Recovered],
        );
        assert_eq!(s.state, State::Listening);
    }
}
