//! relay-core C ABI (ADR-0003).
//!
//! ```c
//! uint32_t relay_core_abi_version(void);
//! char*    relay_core_call(const char* request_json);   // never NULL; free with relay_core_free
//! void     relay_core_free(char* response);
//! ```
//!
//! Requests are JSON objects with an `"op"` field. Responses are always
//! `{"ok": true, "result": ...}` or `{"ok": false, "error": {"code": ..., "message": ...}}`.
//! Panics never cross the boundary: they become `{"ok": false, "error": {"code": "panic"}}`.

use std::ffi::{c_char, CStr, CString};
use std::panic::{catch_unwind, AssertUnwindSafe};

use relay_intent::{normalize_proposal, parse, resolve_name, validate, Action, MAX_PROPOSED_ACTIONS};
use relay_policy::{decide, decide_proposed, risk_of, Autonomy, Decision, PolicyContext, Risk};
use relay_voice::{step, Event, Session};
use serde::{Deserialize, Serialize};
use serde_json::{json, Value};

/// Bumped on any breaking change to the request/response shapes.
pub const ABI_VERSION: u32 = 1;

#[derive(Deserialize)]
#[serde(tag = "op", rename_all = "snake_case")]
enum Request {
    Version,
    /// Parse an utterance and run every step through policy.
    Plan {
        utterance: String,
        #[serde(rename = "final")]
        is_final: bool,
        #[serde(default)]
        autonomy: Autonomy,
    },
    /// Rank real names (installed apps, open windows) against a spoken one.
    ResolveName {
        spoken: String,
        candidates: Vec<String>,
        #[serde(default = "default_limit")]
        limit: usize,
    },
    /// Advance the voice session state machine.
    VoiceStep { session: Session, event: Event },
    /// Validate and authorize actions proposed by a model (untrusted). Unknown kinds are rejected.
    Decide {
        actions: Vec<Value>,
        #[serde(rename = "final")]
        is_final: bool,
        #[serde(default)]
        autonomy: Autonomy,
    },
}

fn default_limit() -> usize {
    3
}

#[derive(Serialize)]
struct PlannedStep {
    action: Action,
    describe: String,
    risk: Risk,
    decision: Decision,
}

#[derive(Serialize)]
struct DecideResponse {
    steps: Vec<PlannedStep>,
    /// Proposals that are not valid Relay actions at all (wrong kind or shape), with the reason.
    rejected: Vec<String>,
    needs_confirmation: bool,
}

#[derive(Serialize)]
struct PlanResponse {
    utterance: String,
    steps: Vec<PlannedStep>,
    unresolved: Vec<String>,
    /// True when any step needs the user's confirmation before the plan runs.
    needs_confirmation: bool,
}

/// Handle one JSON request. Pure Rust entry point (also used by tests and the C ABI).
#[must_use]
pub fn handle(request: &str) -> String {
    let response = match catch_unwind(AssertUnwindSafe(|| dispatch(request))) {
        Ok(Ok(result)) => json!({ "ok": true, "result": result }),
        Ok(Err((code, message))) => json!({ "ok": false, "error": { "code": code, "message": message } }),
        Err(_) => json!({ "ok": false, "error": { "code": "panic", "message": "relay-core panicked" } }),
    };
    response.to_string()
}

fn dispatch(request: &str) -> Result<Value, (&'static str, String)> {
    let req: Request = serde_json::from_str(request).map_err(|e| ("bad_request", e.to_string()))?;
    let to_value = |v: &dyn erased::Ser| v.to_json();
    match req {
        Request::Version => Ok(json!({ "abi": ABI_VERSION, "crate": env!("CARGO_PKG_VERSION") })),
        Request::Plan { utterance, is_final, autonomy } => {
            let plan = parse(&utterance);
            let ctx = PolicyContext { autonomy, transcript_final: is_final };
            let steps: Vec<PlannedStep> = plan
                .steps
                .into_iter()
                .map(|action| PlannedStep {
                    describe: action.describe(),
                    risk: risk_of(&action),
                    decision: decide(&action, &ctx),
                    action,
                })
                .collect();
            let needs_confirmation = steps.iter().any(|s| matches!(s.decision, Decision::Confirm { .. }));
            Ok(to_value(&PlanResponse { utterance: plan.utterance, steps, unresolved: plan.unresolved, needs_confirmation }))
        }
        Request::ResolveName { spoken, candidates, limit } => Ok(to_value(&resolve_name(&spoken, &candidates, limit))),
        Request::Decide { actions, is_final, autonomy } => {
            let ctx = PolicyContext { autonomy, transcript_final: is_final };
            let mut steps = Vec::new();
            let mut rejected = Vec::new();
            if actions.len() > MAX_PROPOSED_ACTIONS {
                rejected.push(format!("{} actions proposed; only the first {MAX_PROPOSED_ACTIONS} are considered", actions.len()));
            }
            for raw in actions.into_iter().take(MAX_PROPOSED_ACTIONS) {
                match serde_json::from_value::<Action>(raw) {
                    Ok(action) => {
                        let action = normalize_proposal(action);
                        let decision = match validate(&action) {
                            Ok(()) => decide_proposed(&action, &ctx),
                            Err(reason) => Decision::Deny { reason },
                        };
                        steps.push(PlannedStep { describe: action.describe(), risk: risk_of(&action), decision, action });
                    }
                    Err(e) => rejected.push(e.to_string()),
                }
            }
            let needs_confirmation = steps.iter().any(|s| matches!(s.decision, Decision::Confirm { .. }));
            Ok(to_value(&DecideResponse { steps, rejected, needs_confirmation }))
        }
        Request::VoiceStep { session, event } => {
            step(session, &event).map(|s| to_value(&s)).map_err(|e| ("invalid_transition", e.to_string()))
        }
    }
}

/// Tiny helper so the match arms above can serialize different types uniformly.
mod erased {
    pub trait Ser {
        fn to_json(&self) -> serde_json::Value;
    }
    impl<T: serde::Serialize> Ser for T {
        fn to_json(&self) -> serde_json::Value {
            serde_json::to_value(self).unwrap_or(serde_json::Value::Null)
        }
    }
}

/// ABI version of this library.
#[no_mangle]
pub extern "C" fn relay_core_abi_version() -> u32 {
    ABI_VERSION
}

/// Handle a JSON request. Returns a heap string that must be released with [`relay_core_free`].
///
/// # Safety
/// `request` must be NULL or a valid pointer to a NUL-terminated string that stays alive for
/// the duration of the call.
#[no_mangle]
pub unsafe extern "C" fn relay_core_call(request: *const c_char) -> *mut c_char {
    let response = if request.is_null() {
        json!({ "ok": false, "error": { "code": "null_request", "message": "request was NULL" } }).to_string()
    } else {
        // SAFETY: caller guarantees a valid NUL-terminated string (see # Safety).
        match unsafe { CStr::from_ptr(request) }.to_str() {
            Ok(text) => handle(text),
            Err(_) => json!({ "ok": false, "error": { "code": "bad_utf8", "message": "request was not UTF-8" } })
                .to_string(),
        }
    };
    // JSON output never contains interior NULs (serde_json escapes U+0000).
    CString::new(response).map_or(std::ptr::null_mut(), CString::into_raw)
}

/// Release a string returned by [`relay_core_call`]. NULL is ignored.
///
/// # Safety
/// `response` must be NULL or a pointer returned by `relay_core_call` that has not been freed.
#[no_mangle]
pub unsafe extern "C" fn relay_core_free(response: *mut c_char) {
    if !response.is_null() {
        // SAFETY: pointer came from CString::into_raw in relay_core_call and is freed once.
        drop(unsafe { CString::from_raw(response) });
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn call(req: Value) -> Value {
        serde_json::from_str(&handle(&req.to_string())).expect("response is JSON")
    }

    #[test]
    fn version() {
        assert_eq!(call(json!({ "op": "version" }))["result"]["abi"], 1);
    }

    #[test]
    fn plan_runs_policy_on_every_step() {
        let r = call(json!({ "op": "plan", "utterance": "open notepad and close chrome", "final": true }));
        assert_eq!(r["ok"], true);
        let steps = r["result"]["steps"].as_array().expect("steps");
        assert_eq!(steps[0]["decision"]["decision"], "allow");
        assert_eq!(steps[1]["decision"]["decision"], "confirm");
        assert_eq!(r["result"]["needs_confirmation"], true);
    }

    #[test]
    fn partial_transcript_plan_is_denied() {
        let r = call(json!({ "op": "plan", "utterance": "open notepad", "final": false }));
        assert_eq!(r["result"]["steps"][0]["decision"]["decision"], "deny");
    }

    #[test]
    fn voice_step_and_invalid_transition() {
        let ok = call(json!({ "op": "voice_step",
            "session": { "state": "idle", "always_on": false },
            "event": { "event": "activate", "always_on": true } }));
        assert_eq!(ok["result"], json!({ "state": "listening", "always_on": true }));
        let bad = call(json!({ "op": "voice_step",
            "session": { "state": "idle", "always_on": false }, "event": { "event": "confirmed" } }));
        assert_eq!(bad["error"]["code"], "invalid_transition");
    }

    #[test]
    fn decide_validates_and_authorizes_model_proposals() {
        let r = call(json!({ "op": "decide", "final": true, "actions": [
            { "kind": "open_app", "app": "Calculator" },
            { "kind": "open_app", "app": "cmd /c del everything" },
            { "kind": "close_app", "app": "Notepad" },
            { "kind": "format_disk", "drive": "C" }
        ]}));
        let steps = r["result"]["steps"].as_array().expect("steps");
        assert_eq!(steps.len(), 3);
        assert_eq!(steps[0]["decision"]["decision"], "allow");
        assert_eq!(steps[1]["decision"]["decision"], "deny");
        assert_eq!(steps[2]["decision"]["decision"], "confirm");
        let typed = call(json!({ "op": "decide", "final": true, "actions": [{ "kind": "type_text", "text": "hi" }] }));
        assert_eq!(typed["result"]["steps"][0]["decision"]["decision"], "confirm");
        let many: Vec<Value> = (0..12).map(|_| json!({ "kind": "tell_time" })).collect();
        let capped = call(json!({ "op": "decide", "final": true, "actions": many }));
        assert_eq!(capped["result"]["steps"].as_array().expect("steps").len(), 8);
        assert_eq!(r["result"]["rejected"].as_array().expect("rejected").len(), 1);
        assert_eq!(r["result"]["needs_confirmation"], true);
    }

    #[test]
    fn decide_never_acts_on_a_partial_transcript() {
        let r = call(json!({ "op": "decide", "final": false, "actions": [{ "kind": "open_app", "app": "Calculator" }] }));
        assert_eq!(r["result"]["steps"][0]["decision"]["decision"], "deny");
    }

    #[test]
    fn bad_json_is_an_error_not_a_crash() {
        let r: Value = serde_json::from_str(&handle("{nope")).expect("json");
        assert_eq!(r["error"]["code"], "bad_request");
    }

    #[test]
    fn c_abi_round_trip_and_null_safety() {
        let req = CString::new(r#"{"op":"version"}"#).expect("cstring");
        // SAFETY: valid NUL-terminated request; response freed exactly once.
        unsafe {
            let out = relay_core_call(req.as_ptr());
            assert!(!out.is_null());
            let text = CStr::from_ptr(out).to_str().expect("utf8").to_owned();
            relay_core_free(out);
            assert!(text.contains(r#""ok":true"#));
            let null_out = relay_core_call(std::ptr::null());
            assert!(CStr::from_ptr(null_out).to_str().expect("utf8").contains("null_request"));
            relay_core_free(null_out);
            relay_core_free(std::ptr::null_mut());
        }
    }
}
