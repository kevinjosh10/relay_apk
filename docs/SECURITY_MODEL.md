# Security model and threat model

Status: **Phase 0 design.** Mitigations are requirements, not implemented controls, until `PROGRESS.md` records evidence.

## Assets

| Asset | Where it lives | Never goes to |
|---|---|---|
| User API keys | platform secure storage only | prompts, logs, analytics, sync, workflows, other devices (unless deliberately enrolled) |
| Credentials, OTPs, UPI/bank PINs, unlock secrets | **never collected** (credentials only via OS credential providers) | anywhere |
| Microphone audio | memory, transiently; never retained by default | unapproved providers |
| Screen observations | memory; persisted only as approved, minimized history | cloud models unless the user's policy allows, per request |
| Memories, preferences, task state | local SQLite, encrypted at rest where supported | sync unless explicitly enabled, end-to-end encrypted |
| Device identity keys | platform secure storage | anywhere |

## Trust levels

1. **Trusted user instruction** — finalized utterance from the user's own activation, or direct UI input. May start objectives.
2. **System policy** — autonomy level, grants, local-only mode, provider allow-lists. Deterministic; model output cannot change it.
3. **Observed content** — screens, web pages, notifications, OCR text, documents, community workflows, provider responses describing them. *Data only*, tagged untrusted end to end.
4. **AI proposal** — model output. Validated by policy before any use.
5. **Verified outcome** — postcondition observed after acting. The only basis for reporting success.

## Authorization model

- Every `ActionProposal` carries device, app, target element, observation version, evidence, preconditions, required permissions, expected postconditions, risk class and authorization reference.
- `relay-core` policy decides **allow / confirm / deny** from: autonomy level (Guide, Assist, Delegate), risk class, grants, observation freshness and target identity.
- `AuthorizationGrant` binds device, user, action kind, target, amount (where relevant), context, task and expiry. Grants never transfer to another device or action unless their scope says so.
- Consequential actions (sending, paying, deleting, purchasing, publishing, changing security settings) always require explicit confirmation from a *final* utterance or direct input — never a partial transcript.
- Outcome-unknown financial or irreversible actions are never retried automatically.
- A global stop works locally with no network; remote cancellation propagates to paired devices.

## Threats

| # | Threat | Vector | Mitigations | Phase |
|---|---|---|---|---|
| T1 | Malicious screen content / prompt injection | text in apps, web pages, notifications, OCR telling Relay to act | content tagged untrusted; system prompts separate it; policy validates every proposal against user objective; consequential actions need confirmation | 4–6 |
| T2 | Compromised or misbehaving provider | provider returns harmful plans or exfiltrates data | outputs are proposals only; minimum-necessary context; per-provider privacy class; local-only mode; allow-lists | 2, 6 |
| T3 | Malicious community workflow | hidden actions, secrets, network calls | declarative schema only, no executable code; permission review; validation + moderation; signed manifests; replay requires re-authorization | 11 |
| T4 | Credential exposure | logs, prompts, screenshots, clipboard, a11y events | secure storage; redaction at log sinks; observation suspended on protected auth screens; never read password fields | 1–10 |
| T5 | Remote-device abuse | paired device issues unauthorized actions | receiving device validates every request locally; scoped permissions (read-only / handoff / remote execution); visible indicator; revocation | 7 |
| T6 | Replay attacks | captured mesh messages re-sent | authenticated encryption with nonces; action IDs + idempotency keys; leases; expiry | 7 |
| T7 | Stale authorization | screen changed between confirm and act | proposals bound to observation version; re-observe before dispatch; target identity check | 6 |
| T8 | Cross-session leakage | context of one user/task in another | session-scoped memory retrieval; tenant isolation in backend; explicit scopes | 6, 9 |
| T9 | Unauthorized sync | data leaves device without consent | sync off by default; per-category opt-in; end-to-end encryption; secrets never synced | 7, 9 |
| T10 | Unexpected application transition | action lands in a different app/window | foreground-window and package validation before every dispatch; Delta flags app switches | 5, 6 |
| T11 | Compromised local network | MITM on mesh traffic | mutually authenticated encrypted channel with pinned device keys; out-of-band pairing verification (QR / spoken code) | 7 |
| T12 | OS security bypass via automation | input simulation against UAC/TCC/secure fields | never automate secure desktop, auth prompts or permission dialogs; hand control to the user | all |
| T13 | Malicious custom endpoint | user-configured URL harvests keys/data | HTTPS required except loopback/LAN host explicitly marked; key bound to its configured origin; warnings; no redirects to other origins with credentials | 2 |
| T14 | Model/runtime supply chain | tampered model or native library | checksums + verified sources in the model manager; dependency scanning; pinned versions | 3, 8 |

## Logging and telemetry

- Structured logs with a redaction layer at the sink (keys, tokens, PII patterns, transcript bodies by default).
- No analytics by default. Any opt-in telemetry excludes content.

## Local-only mode guarantees

- No network sockets opened except loopback and explicitly approved LAN hosts.
- Cloud providers are disabled at the router level, not just hidden in the UI.
- Verified by running acceptance flows with network interfaces disabled (Phase 13).
