# Relay architecture

Status: **Phase 0 design.** Nothing below is implemented yet unless `docs/PROGRESS.md` says so.

## Principles

1. **Standalone-first, offline-first** (ADR-0002). Each platform app is a complete Relay: all six engines, local memory, provider configuration, policy, offline voice. The mesh, sync and backend only *add* capability.
2. **Share semantics, not operating systems.** Contracts, policy, Delta algorithms, intent models, workflow definitions and state machines are shared. Audio capture, screen observation, native UI, permissions, credential storage and action dispatch stay native.
3. **One deterministic core** (ADR-0003). `relay-core` (Rust) runs in-process on every platform behind a small C ABI that exchanges versioned JSON messages (ADR-0004). It never touches audio devices, screens, keychains or the network directly.
4. **Model proposes, policy disposes.** Model output is an untrusted proposal. A deterministic local policy engine in `relay-core` validates it against the current observation, autonomy level and authorization grants before any action is dispatched.
5. **Least invasive perception.** Accessibility tree first, local OCR second, selective multimodal inference third, human help fourth.

## System view

```mermaid
flowchart TB
  subgraph APP["Platform app — Android · Windows · macOS (complete on its own)"]
    UI["Native UI<br/>Compose · WinUI 3 · SwiftUI"]
    subgraph AD["Platform adapters — Kotlin · C# · Swift"]
      AUD["Audio I/O<br/>capture · VAD · playback · focus"]
      PER["Perception<br/>a11y tree · OCR · capture · camera"]
      EXE["Action dispatch<br/>semantic first, input simulation last"]
      SEC["Secure storage<br/>Keystore · DPAPI/CredMan · Keychain"]
      DB["Local SQLite<br/>Room · Microsoft.Data.Sqlite · GRDB"]
      LI["Local speech<br/>platform STT/TTS · later Whisper small / Piper<br/>(no local LLM, ADR-0009)"]
    end
    CORE["relay-core (Rust, in-process)<br/>voice state machine · intent · delta · policy<br/>memory model · workflows · provider routing · mesh · sync"]
  end
  UI <--> AD
  AD <-- "C ABI · JSON messages (relay.v1)" --> CORE
  AD -- "HTTPS / WSS with the user's own keys (optional)" --> CLOUD["Cloud providers"]
  CORE -. "optional, end-to-end encrypted" .-> MESH["Paired Relay devices"]
  CORE -. "optional, no execution authority" .-> BE["Relay backend<br/>relay · sync · community"]
```

## The six engines

| Engine | Shared in `relay-core` | Native per platform |
|---|---|---|
| **Voice** | 15-state session machine, barge-in rules, speech planning, clarification policy | microphone, AEC/NS, VAD runtime, playback, audio focus, Bluetooth/headset routing |
| **Intent** | `TaskIntent` model, slot tracking, correction handling, replanning, risk tagging | — (reasoning calls go through the provider gateway) |
| **Delta** | snapshot normalization, stable IDs, structural hashing, diffing, ranking, announcement scheduling | event sources (AccessibilityEvent, UIA events, AXObserver), coalescing hooks |
| **Perception** | evidence fusion, confidence, untrusted-content tagging | a11y tree walkers, OCR (ML Kit / Windows.Media.Ocr / Vision), capture, camera |
| **Execution** | observe→plan→validate→authorize→act→verify loop, budgets, idempotency, outcome classification | action dispatch, foreground/target re-checks, postcondition observation |
| **Memory** | record model, scopes, retention, retrieval ranking | SQLite storage, encryption at rest, export/delete UI |

Supplementary subsystems — provider routing, authorization, decision assistance, device sync, Digital Guardian, workflow learning, dynamic interfaces, offline inference — are layered on these.

## The voice loop

```mermaid
sequenceDiagram
  actor U as User
  participant P as Platform (audio · UI · perception · actions)
  participant C as relay-core
  participant M as Model (local or BYOK cloud)
  U->>P: activation (hotkey · button · headset)
  P-->>U: local earcon (target < 150 ms)
  P->>P: capture → VAD → transcription (local or provider)
  P->>C: TranscriptEvent(final)
  C->>M: intent resolution with minimum necessary context
  M-->>C: TaskIntent / ActionProposal (untrusted)
  C->>P: request observation
  P-->>C: ScreenSnapshot v(n)
  C->>C: policy validates proposal against v(n), autonomy, grants
  alt consequential or ambiguous
    C-->>P: AuthorizationRequest (read-back plan)
    P-->>U: spoken read-back
    U->>P: explicit confirmation
  end
  C->>P: execute(action bound to v(n))
  P->>P: re-check foreground window + target, dispatch
  P-->>C: ScreenSnapshot v(n+1)
  C->>C: verify postconditions → ExecutionResult
  C-->>P: speech plan
  P-->>U: spoken outcome (interruptible at any point)
```

Interruption at any state stops narration immediately and suspends pending actions; resuming requires re-observation.

## Trust boundaries

| Level | Examples | Treatment |
|---|---|---|
| Trusted user instruction | final transcript from the user's own activation | may start objectives; consequential steps still need confirmation |
| System policy | autonomy level, grants, local-only mode | deterministic, never overridable by model output |
| Observed content | screens, web pages, notifications, documents, OCR text | data only; tagged untrusted; never executed as instructions |
| AI proposal | model output | validated by policy before use |
| Verified outcome | postcondition observed after an action | the only basis for reporting success |

## Persistence

Each platform stores its own data in SQLite (Room, Microsoft.Data.Sqlite, SQLite/GRDB). The *logical* schema — tables, retention rules, export format — is specified once under `shared/contracts` so the three stores stay equivalent; each platform ships conformance tests against shared fixtures. Secrets never enter these databases.

## Open architectural questions (resolved by ADRs in their phase)

- **Provider transport** (Phase 2): Rust HTTP client in `relay-core` (one implementation, rustls) versus native HTTP stacks (OkHttp / HttpClient / URLSession) behind a shared routing core.
- **Mesh transport** (Phase 7): Noise-protocol channel versus mutually-authenticated TLS 1.3 with pinned device keys; discovery via mDNS/DNS-SD.
- **Local inference isolation** (Phase 8): in-process versus helper process per platform, decided by measured crash/memory behaviour.
- **Binding generation** (Phase 2+): the hand-written C ABI stays the stable surface; UniFFI may be evaluated for Kotlin/Swift ergonomics. No C# generator is assumed.
