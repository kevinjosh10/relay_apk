# Implementation plan

Phases follow `docs/PRODUCT_SPEC.md` §41. Every phase ends with compilation, regression tests, evidence logged in `docs/PROGRESS.md`, updated feature status, and a push. A phase that cannot finish on one platform records the blocker and the compliant alternative instead of marking it done.

**Gate applied to every phase from Phase 1 on:** each platform is validated *standalone* — other devices disconnected, sync disabled, backend unavailable — and the applicable flows are re-run with all network interfaces disabled and no API keys.

| Phase | Goal | Exit evidence |
|---|---|---|
| **0** | Research and environment validation | `docs/ENVIRONMENT.md` from real inspection; repo inspected; engineering docs + ADRs; monorepo skeleton; first push |
| **1a** | Design system | token source + generators (Kotlin, XAML, Swift); logo master + derived assets; bundled OFL fonts with licences; automated WCAG contrast check passing |
| **1b** | Contracts and core | JSON Schemas for the 19 core contracts with valid/invalid fixtures; `relay-core` Rust workspace; voice-session state machine with exhaustive transition tests; C ABI with version handshake; `cargo test` green on the host |
| **1c** | Android foundation | Gradle project (pinned toolchains); Compose M3 theme from tokens; bundled fonts; launcher icon from the logo; onboarding (language, mode, autonomy) persisted in DataStore; Room database with migration test; TalkBack semantics; `assembleDebug` + unit tests green; install on emulator/device when available |
| **1d** | Windows and macOS foundations, CI | WinUI 3 shell and SwiftUI shell consuming the same tokens; GitHub Actions for Rust, Android, Windows and macOS; CI logs are the build evidence for Windows/macOS until local toolchains exist |
| **2** | Provider Gateway, BYOK, Provider Studio | capability registry; per-capability provider interfaces; secure key storage on each OS; connection tests against real endpoints (keys supplied by owner); fallback chains with circuit breakers |
| **3** | Real-time voice | interruptible pipeline; on-device STT/TTS fallbacks; Sherpa-ONNX / whisper.cpp integration; model manager with checksums, resumable downloads, licences, user consent; multilingual handling |
| **4** | Perception adapters | AccessibilityService / UI Automation / AXUIElement observers; OCR; capture with consent; camera; protected-screen handling |
| **5** | Delta | shared diff + ranking + announcement scheduler; "what changed / what did you skip / read everything"; highlighting |
| **6** | Intent, policy, execution | `TaskIntent`, deterministic authorization, platform execution adapters, verification, recovery, action history |
| **7** | Device Mesh | device identity, accessible pairing (QR + spoken code), encrypted local transport, revocation, task handoff |
| **8** | Distributed local inference | computer-as-host for paired devices, host selection, local-only policy, fallback |
| **9** | Memory and assistance | memory engine, digital twin, notifications, decisions, dynamic UI, Digital Guardian, Voice Undo, proactive help |
| **10** | Credentials and finance | OS credential integration, accessible authentication handoff, payment preparation (never PIN/OTP capture), physical-to-digital |
| **11** | Workflows and community | teach-once recording, versioned workflows, community validation/moderation, human handoff, personalization |
| **12** | Frontend completion | full screen inventory (§34), all operational states, adaptive layouts, motion with reduced-motion |
| **13** | Verification | 100-scenario acceptance suite per platform, accessibility evaluation, security audit, benchmarks |
| **14** | Release | signed APK/AAB, Windows installer, APP/DMG (signing/notarization with owner credentials), release evidence |

## Current phase

See `docs/PROGRESS.md`.
