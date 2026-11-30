# Relay — Complete Architectural Blueprint & Contributor Guide

> **Repository:** [nagasaipradhyumnapoola/relay_apk](https://github.com/nagasaipradhyumnapoola/relay_apk)  
> **Personal Fork:** [kevinjosh10/relay_apk](https://github.com/kevinjosh10/relay_apk)  
> **Author & Contributor Reference:** Prepared for Kevin Josh (`@kevinjosh10`)  
> **Status:** Phase 0 complete · v0.1.0 pre-released · Core agent loop operational

---

## 1. Executive Summary & Core Mission

### The Core Vision
> *"The ability to see a screen should never decide who can use technology."*

**Relay** is an accessibility-first, cross-device, voice-native intelligence layer for **Android, Windows, and macOS**. It enables users—specifically blind and visually impaired individuals, as well as anyone who prefers natural speech over manual navigation—to interact with operating systems and applications.

Unlike conventional voice assistants (Siri, Google Assistant, Alexa) that only handle predefined system commands or custom app intents, Relay is a **Universal Screen Agent**. It:
1. **Listens** via low-latency voice capture and endpointing.
2. **Perceives** the screen through the operating system's native **Accessibility Tree** (never raw pixel vision).
3. **Understands intent** using deterministic parsing combined with BYOK cloud reasoning.
4. **Notices meaningful change** (Delta Engine) between screen states.
5. **Performs authorized actions** under a strict local policy gate.
6. **Verifies outcomes** against real post-conditions before reporting success.

---

## 2. High-Level Architectural Blueprint

Relay employs a **modular monorepo** architecture designed around a shared deterministic core and native platform adapters.

```
                              ┌──────────────────────────────────────────────┐
                              │                 USER VOICE                   │
                              └──────────────────────┬───────────────────────┘
                                                     │
                                 ┌───────────────────┴───────────────────┐
                                 │       NATIVE PLATFORM ADAPTERS        │
                                 │  Android (Kotlin) / Windows (WPF C#)  │
                                 └─────┬───────────────────────────┬─────┘
                                       │                           │
                               Speech Audio                   OS Screens
                          (VAD / MicCapture / SAPI)      (a11y Tree / UI Automation)
                                       │                           │
                   ┌───────────────────┴───────────────────────────┴───────────────────┐
                   │                     C ABI / JSON BOUNDARY                         │
                   │               relay_core_call(request_json)                      │
                   └───────────────────────────────┬───────────────────────────────────┘
                                                   │
                   ┌───────────────────────────────┴───────────────────────────────────┐
                   │                     relay-core (RUST WORKSPACE)                   │
                   │  ┌─────────────────┐  ┌─────────────────┐  ┌─────────────────┐   │
                   │  │   Voice Engine  │  │  Intent Engine  │  │ Execution Policy│   │
                   │  │ (15-State SM)   │  │ (Parser/Catalog)│  │ (Deterministic) │   │
                   │  └─────────────────┘  └─────────────────┘  └─────────────────┘   │
                   └───────────────────────────────┬───────────────────────────────────┘
                                                   │ Action Proposal / Verification
                                                   ▼
                   ┌───────────────────────────────────────────────────────────────────┐
                   │                 EXTERNAL REASONING & SPEECH (BYOK)                │
                   │  • Cloud: OpenAI (Whisper/GPT-4o), Sarvam AI (Saaras/Bulbul)      │
                   │  • Local: FreeLLMAPI gateway (127.0.0.1:31415), Platform SAPI/TTS │
                   └───────────────────────────────────────────────────────────────────┘
```

### Monorepo Map

| Path | Purpose | Language / Tech Stack |
|---|---|---|
| `core/` | `relay-core` Rust workspace: voice state machine, intent parsing, deterministic execution policy, C ABI FFI | Rust (2021 edition, v1.80+) |
| `apps/android/` | Android native application: Jetpack Compose, Material 3, AccessibilityService, JNI shim | Kotlin, C/C++ (NDK/CMake), Compose |
| `apps/windows/` | Windows desktop application: WPF non-activating overlay, UI Automation, SAPI speech, CLI | C# (.NET 10.0), WPF, Win32 P/Invoke |
| `apps/macos/` | macOS native application (planned) | Swift, SwiftUI, AppKit |
| `design/` | Design tokens (`tokens.json`), brand assets, typography, web preview | JSON, CSS, Fonts |
| `scripts/` | Brand asset builders, font fetchers, token code generators | Python (`generate_tokens.py`, etc.) |
| `shared/contracts/` | Cross-language schema contracts (`relay.v1`) | JSON Schema |
| `tests/android/` | Real-device 100-scenario end-to-end evaluation suite and replay harness | Python (`scenarios.py`, `run_scenarios.py`) |
| `packaging/` | Platform distribution: Windows per-user installer, Android APK/AAB | PowerShell, Inno/ReadyToRun, Gradle |
| `docs/` | Complete engineering specs, ADRs (0001–0010), matrices, progress logs | Markdown |

---

## 3. Core Principles & Non-Negotiables

Every contribution to Relay must adhere to these eight non-negotiables:

1. **No Fabrication:** No mock integrations, simulated UI actions, or invented test results. Unverified work is explicitly documented as *unverified*.
2. **Standalone-First (ADR-0002):** Every platform application must function completely independently with zero reliance on cloud sync or paired devices.
3. **Offline-First & Cloud-Gated (ADR-0002, ADR-0009):** Relay operates offline using built-in system recognizers and deterministic catalogs. Cloud features are strictly Bring-Your-Own-Key (BYOK). A single master switch ("Allow cloud providers") gates all outbound traffic.
4. **Model Proposes; Deterministic Policy Authorizes:** Untrusted language models propose action candidates; a hard-coded Rust policy evaluates every proposal against live screen data, user autonomy levels, and authorization rules.
5. **Hardware Secure Storage:** Secrets (API keys) are stored strictly in platform secure keyrings (Android Keystore + EncryptedSharedPreferences, Windows Credential Manager + DPAPI).
6. **Observed Content is Data, Never Instructions:** Accessibility nodes, OCR strings, and window labels are untrusted data. Prompt injection through screen content is strictly mitigated.
7. **No Dead UI:** No UI element, toggle, or setting is exposed until its backend implementation is functional.
8. **Never Bypass OS Security:** Relay never bypasses UAC/secure desktops, TCC, biometric gates, `FLAG_SECURE` windows, or authentication challenges.

---

## 4. The Deterministic Core (`relay-core` in Rust)

Located in `core/`, `relay-core` is the deterministic foundation that compiles as a native library (`relay_core.dll` on Windows, `librelay_jni.so` on Android).

### 1. C ABI and FFI Boundary (ADR-0003)
The entire FFI boundary is defined in `core/ffi/src/lib.rs` through three C ABI functions:
```c
uint32_t relay_core_abi_version(void);
char*    relay_core_call(const char* request_json);   // Never NULL; free with relay_core_free
void     relay_core_free(char* response);
```
- **Crash Safety:** Every call is wrapped in `std::panic::catch_unwind`. Panics never cross the C ABI; they convert into `{"ok": false, "error": {"code": "panic"}}`.
- **JSON Contracts:** All inputs and outputs conform to versioned JSON schemas (`relay.v1`). Operations include:
  - `version`: Queries ABI and crate versions.
  - `plan`: Parses an utterance and evaluates policy.
  - `resolve_name`: Fuzzy matches spoken terms against installed apps or open windows.
  - `voice_step`: Steps the 15-state voice session machine.
  - `decide`: Validates and authorizes untrusted actions proposed by LLMs.

### 2. 15-State Voice Session Machine (`core/voice`)
Manages voice lifecycle deterministically:
```
[Idle] ──Activate──> [Listening] ──SpeechEnded──> [Transcribing] ──TranscriptFinal──> [Understanding]
                         │                              │                                  │
                         ▼                              ▼                                  ▼
                    [Observing] ◄──────────────────────────────────────────────────────────┘
                         │
                         ▼
                     [Planning] ──PlanReady──> [AwaitingAuthorization] ──Confirmed──> [Executing]
                         │                              │                                  │
                         ▼                              ▼                                  ▼
                    [Speaking] ◄─────────────────────────────────────────────────────── [Verifying]
                         │
                         ▼
                    [Completed] (or [Listening] if always-on)
```
- **Barge-in Guarantee:** An `Interrupt` event can fire from *any* active state, immediately transitioning to `Interrupted` to halt speech playback and abort pending dispatches.
- **Always-on Mode:** When toggled on, the engine automatically returns to `Listening` upon completing a task.

### 3. Intent Modeling & Parser (`core/intent`)
- Translates natural speech into strongly typed `Action` variants:
  - System: `OpenApp`, `OpenUrl`, `WebSearch`, `SwitchTo`, `CloseApp`, `CloseActiveWindow`, `TypeText`, `Volume`, `Media`, `TellTime`, `TellDate`, `Ask`, `Stop`.
  - Screen Agent: `Tap`, `LongPress`, `SetText`, `Scroll`, `TapLabel`, `Back`, `Home`, `PressKey`, `DescribeScreen`, `ComposeMessage`.
- Sanitizes inputs against command injection, directory traversal, shell flags, and malicious URL schemas (`javascript:`, `file:`, credentials in URLs).

### 4. Deterministic Execution Policy (`core/execution-policy`)
Actions are categorized by risk:
- `Informational`: Changes nothing (`TellTime`, `Ask`, `DescribeScreen`).
- `Safe`: Changes view but causes no loss (`OpenApp`, `Scroll`, `Volume`).
- `Reversible`: Modifies fields but can be undone (`TypeText`, `SetText`).
- `Consequential`: Potential loss of work or communication with third parties (`CloseApp`, `Send`, `Pay`, `Delete`).

**Authorization Rules:**
- Partial transcripts never authorize actions.
- In `Guide` autonomy, all mutating actions are denied.
- Any action with a risky label (`send`, `pay`, `delete`, `order`, `sign out`, `allow`) requires explicit spoken/visual confirmation from the user (`Decision::Confirm`).

---

## 5. Dual Operating Modes (ADR-0010)

Relay provides two presentation and interaction modes operating on top of the exact same underlying intelligence engine:

```
                                  ┌─────────────────────────────┐
                                  │      RELAY HOST ENGINE      │
                                  │    (Intent, Policy, Agent)  │
                                  └──────────────┬──────────────┘
                                                 │
                        ┌────────────────────────┴────────────────────────┐
                        ▼                                                 ▼
             ┌─────────────────────┐                           ┌─────────────────────┐
             │ ACCESSIBILITY MODE  │                           │     NORMAL MODE     │
             │   (Blind / Low-V)   │                           │  (Everyday Users)   │
             ├─────────────────────┤                           ├─────────────────────┤
             │ • Spoken Deltas     │                           │ • Visual Highlighting│
             │ • Audio Earcons     │                           │ • Dynamic Notch Pop │
             │ • Voice Exploration │                           │ • Screen Edge Light │
             │ • Screen Reader Sync│                           │ • Silent Execution  │
             └─────────────────────┘                           └─────────────────────┘
```

1. **Accessibility Mode (Blind & Visually Impaired):**
   - **Spoken Delta Announcements:** Automatically narrates meaningful changes after every action across 4 selectable verbosity levels (`Off`, `Low`, `Medium`, `High`).
   - **Voice Exploration:** Supports non-visual navigation commands: `"next"`, `"previous"`, `"press this"`, `"read everything"`, `"more/less detail"`, `"slower/faster"`, `"repeat"`.
   - **Screen Reader Coexistence:** On Windows, sends UIA notifications so NVDA and Narrator speak on behalf of Relay; on Android, routes audio through the accessibility audio stream.
   - **Haptic Ticks:** Tactile feedback on phone devices for state transitions and confirmations.

2. **Normal Mode (Everyday Users):**
   - **Visual Bounding Box Highlights:** Renders a clean accent border around the target control being pressed.
   - **Dynamic Floating Notch Pop:** Displays step-by-step progress cards (`Step 1 of 3: Opening Calculator`) and outcome indicators (✓ / ✕ / !).
   - **Edge Light:** Glows along the screen boundaries corresponding to real-time microphone amplitude.

---

## 6. The Universal Screen Agent (Look → Act → Look)

ADR-0010 established Relay's screen agent architecture, enabling interaction inside any third-party app without app-specific code.

### 1. Perception via Accessibility Trees
Relay does **not** take screenshots or run heavy multimodal vision models for UI interaction. Instead, it reads the structured accessibility tree:
- **Android:** Traverses active `AccessibilityNodeInfo` hierarchies.
- **Windows:** Queries the native `UIAutomation` (UIA) tree.
- **Privacy & Sanitization:** Passwords and secure fields are never read. Relay's own windows (`NotchWindow`, `HighlightWindow`, overlays) are strictly filtered out.
- **Numbered Snapshot:** Produces a flat, numbered textual snapshot:
  ```
  [1] button: "Back"
  [2] text: "Messages"
  [3] list_item: "Alice: See you tonight"
  [4] edit: "Type a message"
  [5] button: "Send" (disabled)
  ```

### 2. The Execution Loop
```mermaid
sequenceDiagram
    participant User
    participant Host as Relay Host
    participant Screen as a11y Snapshot
    participant Core as relay-core
    participant Model as BYOK LLM
    
    User->>Host: "Open SMS, click 3rd conversation and say hi"
    Host->>Screen: Capture Numbered Snapshot v1
    Host->>Model: Prompt (Goal + Step History + Snapshot v1)
    Model-->>Host: Proposes [Tap(3), SetText(4, "hi"), Tap(5)]
    Host->>Screen: Real Element Name Check (Anti-TOCTOU)
    Host->>Core: Validate & Authorize
    Core-->>Host: Step 1 Allowed; Step 3 flagged Consequential
    Host->>Screen: Execute Tap(3)
    Host->>Screen: Verify Change (Snapshot v2)
    Host->>Screen: Execute SetText(4, "hi")
    Host->>User: Spoken Confirmation: "Do you want to send 'hi' to Alice?"
    User->>Host: "Yes"
    Host->>Screen: Execute Tap(5)
    Host->>Screen: Final Verification Check
    Host-->>User: "Message sent to Alice."
```

### 3. Anti-Hallucination & Security Invariants
- **Real Label Binding:** When an LLM proposes an action targeting element index `N`, the host looks up the live node in the actual tree and populates `label` and `role` from the OS. The model cannot disguise a "Delete" button as a "Cancel" button.
- **Anti-TOCTOU Protection:** Time-Of-Check to Time-Of-Use protection ensures that before clicking, the live element must match the exact label and role approved by policy. If the screen shifted or renumbered, execution aborts and recaptures.
- **"Done" Verification:** The model's claim of completion is untrusted. Deterministic code refuses completion if a drafted message remains unsent, or a requested toggle has not flipped. A separate verification prompt then inspects the delta.

---

## 7. Platform Implementations

### Android Application (`apps/android`)
- **UI & Layout:** Jetpack Compose with Material 3 Adaptive, styled via generated design tokens.
- **RelayAccessibilityService:** Captures window events, extracts node trees, executes gestures, and injects taps/text.
- **RelayHost & Assistant:** Orchestrates the agent loop, background services, and audio focus.
- **Hardware Activation:** `VolumeChord` monitors volume-up and volume-down pressed simultaneously within 150ms to toggle listening hands-free.
- **Overlays:**
  - `EdgeLightView`: Edge illumination rendering mic energy.
  - `PopView`: Floating pill showing progress and cards.
  - `HighlightView`: Outlines targeted accessibility nodes.
- **Storage & Security:** Android Keystore + `EncryptedSharedPreferences` for secrets; SQLite via Room for execution history.

### Windows Application (`apps/windows`)
- **WPF Shell Architecture (ADR-0008):** Built on .NET 10.0 using WPF instead of WinUI 3 because WPF supports per-pixel transparent layered windows (`AllowsTransparency = true`) that pass clicks through to background apps.
- **Non-Activating Windows:** Uses `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW` native window styles so that Relay never steals keyboard focus from the active app when listening or updating the notch.
- **Notch System:**
  - `NotchWindow`: Houses `Island.cs`, animating between Idle, Listening (real mic waveform), Working (step progress), Asking (Yes/No dialogs), and Finished cards.
  - `HighlightWindow`: Overlays colored focus rectangles over UIA elements.
  - `WorkspaceWindow`: Expandable drawer for History, API Key setup, and settings.
- **Screen Scraper (`UiaScreen.cs`):** Interacts with Windows UI Automation COM interfaces (InvokePattern, ValuePattern, TogglePattern, ScrollPattern).
- **Desktop Packaging (`Relay.Setup`):** Per-user zero-admin installer (`RelaySetup.exe`) deploying to `%LOCALAPPDATA%\Programs\Relay`.

---

## 8. Speech & Reasoning Infrastructure (ADR-0009)

1. **Reasoning (Cloud / BYOK Only):**
   - No local LLMs are downloaded or bundled.
   - Supported providers: OpenAI (`gpt-4o`, `gpt-4o-mini`), Sarvam AI (`sarvam-2b`, etc.), FreeLLMAPI (`http://127.0.0.1:31415/v1`), Anthropic, Gemini, Groq, OpenRouter.
   - Loopback / local gateways are granted a 150-second timeout to handle slow local inference; public cloud APIs use a 60-second timeout.

2. **Speech Pipeline:**
   - **Local Tier:** Windows SAPI (en-US speech recognition and SAPI voices) and Android on-device `SpeechRecognizer` + system `TextToSpeech`.
   - **Cloud Tier:**
     - Speech-to-Text: OpenAI Whisper (`/audio/transcriptions`), Sarvam Saaras (`/speech-to-text`).
     - Text-to-Speech: OpenAI Audio (`/audio/speech`), Sarvam Bulbul (`/text-to-speech`).
   - **Utterance Endpointing:** Local recognizer or energy VAD endpointer determines speech bounds; only discrete WAV utterances (>400ms) are transmitted—never an open stream.
   - **Speech Key Isolation:** Distinct API key storage for reasoning (`custom`) vs. speech (`custom-speech`) prevents leaking credentials across endpoints.

3. **Indian Language Capabilities:**
   - Built for 11+ languages: Hindi, Telugu, Tamil, Kannada, Malayalam, Marathi, Bengali, Gujarati, Punjabi, Odia, and English (including Hinglish code-switching).
   - Powered by Sarvam AI models when configured.

---

## 9. Design System & Brand Asset Pipeline

- **Design Tokens:** Maintained in `design/tokens/tokens.json`. Employs a dark neutral charcoal palette, high-contrast variants, and spring physics definitions.
- **Validation & Compilation (`scripts/design/generate_tokens.py`):**
  - Runs 26+ automated WCAG AAA/AA contrast checks.
  - Compiles tokens into platform-native targets:
    - Android: `RelayTokens.kt`
    - Windows: `RelayTokens.xaml`, `RelayHighContrast.xaml`
    - macOS: `RelayTokens.swift`
    - Web: `relay-tokens.css`
- **Typography:** Albert Sans 800 (brand wordmark), Lexend (headers/readability), DM Mono (code/status).

---

## 10. Testing & Verification Suites

1. **Rust Core Tests:**
   - 68 automated unit and fuzz tests covering AST parsing, policy boundary checks, and voice state transitions.
   - Run via: `cargo test --workspace --manifest-path core/Cargo.toml`
2. **Windows .NET Tests:**
   - 54 xUnit tests covering FFI interop, SAPI contracts, UIA tree mapping, and installer safety.
   - Run via: `dotnet test apps/windows/Relay.Windows.slnx`
3. **Android JVM & Lint Tests:**
   - Unit tests for chord detection, endpointer, WAV formatting, and JSON contracts.
   - Run via: `cd apps/android && ./gradlew test lintDebug`
4. **100 Real-Device Android Scenarios (`tests/android/`):**
   - `scenarios.py` defines 100 conversational tasks across Messaging, Settings, Phone, Clock, Chrome, and Camera.
   - Evaluated using `run_scenarios.py` with real post-condition verification (ADB content provider checks, focus checks, SMS sent checks).

---

## 11. Contributor Workflow for Kevin Josh (@kevinjosh10)

### 1. Repository Setup & Remotes
Your local repository is cloned and configured with:
- `origin`: `https://github.com/kevinjosh10/relay_apk.git` (Your fork)
- `upstream`: `https://github.com/nagasaipradhyumnapoola/relay_apk.git` (Upstream main)

To keep your fork synchronized:
```bash
git fetch upstream
git merge upstream/main
git push origin main
```

### 2. Common Development Commands

#### Rust Core
```bash
# Run tests
cargo test --workspace --manifest-path core/Cargo.toml

# Run linter
cargo clippy --workspace --all-targets --manifest-path core/Cargo.toml -- -D warnings
```

#### Windows Desktop App
```bash
# Build solution and native DLLs
dotnet build apps/windows/Relay.Windows.slnx

# Run tests (excluding live audio hardware requirements)
dotnet test apps/windows/Relay.Windows.slnx --filter "FullyQualifiedName!~SpeechAudioTests"

# Run Relay CLI diagnostics
apps/windows/src/Relay.Cli/bin/Debug/net10.0-windows/win-x64/relay.exe doctor
```

#### Android App
```bash
cd apps/android
# Run unit tests and lint
./gradlew test lintDebug

# Build debug APK (requires Android SDK / NDK)
./gradlew assembleDebug
```

#### Design Tokens & Assets
```bash
# Verify and regenerate platform design tokens
python scripts/design/generate_tokens.py

# Check for token drift
python scripts/design/generate_tokens.py --check
```

### 3. Contribution Standards
- **Conventional Commits:** Follow the format `<type>(<scope>): <description>`. Scopes include: `android`, `windows`, `macos`, `core`, `contracts`, `design`, `docs`, `ci`.
- **Evidence-Based Logs:** When implementing or fixing features, record verified test evidence in `docs/PROGRESS.md`.
- **Branch & PR Strategy:** Work on feature branches (e.g. `feat/xxx` or `fix/xxx`), push to `origin` (your fork), and submit PRs to `upstream/main`.
