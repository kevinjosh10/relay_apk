# Feature matrix

Per-platform status of every feature in `PRODUCT_SPEC.md` §3. A feature moves to **done** only with implementation, accessible interaction, permission boundary, failure recovery, automated tests and documented limitations on that platform.

**Legend** — `—` not started · `design` specified, no code · `wip` code in progress · `impl` implemented, not yet verified · `fixture` verified by fixture/unit tests · `emulator` verified on emulator/VM · `device` verified on physical hardware · `done` all completion criteria met · `blocked` (see notes) · `n/a` not applicable on that platform.

Last updated: 2026-11-29 (Android app code complete but not yet run on a device: `impl` = compiled + unit-tested only).

| # | Feature | Phase | Android | Windows | macOS | Notes |
|---|---|---|---|---|---|---|
| 1 | Intent Engine | 6 | impl | wip | — | local commands parsed offline in relay-core; no reasoning provider yet |
| 2 | Universal App Control | 6 | emulator | impl | — | open/switch/close/type via `relay` CLI on dev machine |
| 3 | Smart Accessibility Mode | 4–6 | impl | impl | — | Addendum E dual mode: narration levels, Delta announcements, voice exploration, screen-reader hand-off |
| 4 | Live Screen Intelligence | 4 | emulator | impl | — | accessibility tree (Android) / UI Automation (Windows); no pixels (ADR-0010) |
| 5 | Cross-App Orchestration | 6 | emulator | impl | — | screen agent: look, act, look again; 100-scenario Android suite |
| 6 | Teach Once, Remember Forever | 11 | — | — | — | |
| 7 | Digital Memory | 9 | — | — | — | |
| 8 | Notification Intelligence | 9 | — | — | — | macOS: no supported API to read other apps' notifications |
| 9 | Voice Undo | 9 | — | — | — | |
| 10 | Smart Decision Engine | 9 | — | — | — | |
| 11 | Dynamic Interface Generation | 9 | — | — | — | |
| 12 | Context Continuity | 6 | — | — | — | |
| 13 | Proactive Assistance | 9 | — | — | — | |
| 14 | Community Skill Network | 11 | — | — | — | needs optional backend |
| 15 | Real-World Vision | 4 | — | — | — | desktop: webcam where present |
| 16 | Offline Intelligence | 3, 8 | impl | wip | — | offline SAPI speech + local commands work with no key |
| 17 | Natural Multilingual Voice | 3 | — | — | — | see LANGUAGE_MATRIX.md |
| 18 | Human Handoff | 11 | — | — | — | |
| 19 | Verified Execution | 6 | emulator | impl | — | window/foreground/volume read back; typing and media unverified |
| 20 | Personal Autonomy Levels | 6 | impl | wip | — | policy enforced in relay-core (Assist default); no UI to change it yet |
| 21 | Delta Engine | 5 | — | — | — | shared core (Rust) |
| 22 | Personal Digital Twin | 9 | — | — | — | |
| 23 | Digital Guardian | 9 | — | — | — | |
| 24 | Physical-to-Digital Execution | 10 | — | — | — | |
| 25 | Secure Local Credential Management | 10 | — | — | — | custom vault needs independent security review |
| 26 | Continuous Task Recovery | 6 | — | — | — | |
| 27 | Accessible Authentication | 10 | — | — | — | |
| 28 | Personalized Voice Interaction | 3, 11 | — | — | — | |
| 29 | Explainable Action History | 6 | impl | wip | — | SQLite history with observed outcomes; `relay history` |
| 30 | Contextual Information Retrieval | 9 | — | — | — | |
| 31 | Relay Device Mesh | 7 | — | — | — | optional add-on (ADR-0002) |
| 32 | Encrypted cross-device memory sync | 7, 9 | — | — | — | optional |
| 33 | Cross-device task continuation | 7 | — | — | — | optional |
| 34 | Permission-based remote execution | 7 | — | — | — | optional |
| 35 | Distributed local AI inference | — | n/a | n/a | n/a | dropped by owner (ADR-0009) |
| 36 | Unified device and provider management | 2, 7 | — | — | — | |
| 37 | Cross-device notification intelligence | 9 | — | — | — | optional |
| 38 | Unified workflow library | 11 | — | — | — | |
| 39 | Secure local-network operation | 7 | — | — | — | |
| 40 | Optional personal AI host | — | n/a | n/a | n/a | dropped by owner (ADR-0009) |

## Foundations (not numbered features)

| Item | Phase | Android | Windows | macOS | Shared |
|---|---|---|---|---|---|
| Design tokens + brand assets | 1a | — | — | — | fixture (26 contrast checks) |
| Contracts (`relay.v1`) | 1b | — | — | — | partial: Rust/C# action, decision and voice types; JSON Schemas not written yet |
| `relay-core` + C ABI | 1b | — | wip | — | fixture (49 Rust tests) |
| App foundation (theme, onboarding, persistence) | 1c/1d | — | — | — | n/a |
| CI build pipeline | 1d | — | — | — | — |
