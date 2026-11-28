# Acceptance test matrix

The 100 acceptance scenarios from `PRODUCT_SPEC.md` §43–45. **No scenario has been executed** (Phase 0). Each run records: initial state, utterance, expected and actual interpretation, authorized and executed actions, observations, spoken responses, resulting state, verification evidence, latency, defects, pass/fail — under `tests/acceptance/runs/`.

**Applies** — A Android · W Windows · M macOS · `A→W` cross-device direction.
**Status** — `not run` · `pass` · `fail` · `blocked (reason)` · `n/a`. Evidence type must be stated for every pass: fixture, emulator, integration, physical device, or real-user evaluation.

## Core (1–50)

| # | Scenario | Applies | Android | Windows | macOS |
|---|---|---|---|---|---|
| 1 | Complete accessible onboarding without sight | A W M | not run | not run | not run |
| 2 | Understand and enable required permissions | A W M | not run | not run | not run |
| 3 | Contextually interpret an unfamiliar application | A W M | not run | not run | not run |
| 4 | Retrieve complete screen information after concise narration | A W M | not run | not run | not run |
| 5 | Detect meaningful newly appearing content | A W M | not run | not run | not run |
| 6 | Suppress irrelevant advertisements without permanently hiding information | A W M | not run | not run | not run |
| 7 | Announce an unexpected checkout-price increase | A W M | not run | not run | not run |
| 8 | Interpret a new dialog and pause appropriately | A W M | not run | not run | not run |
| 9 | Detect an unavailable selection and provide verified alternatives | A W M | not run | not run | not run |
| 10 | Accurately report a failed transaction | A W M | not run | not run | not run |
| 11 | Prepare an authorized message for the correct recipient | A W M | not run | not run | not run |
| 12 | Resolve contacts with identical names | A W M | not run | not run | not run |
| 13 | Read private content according to configured privacy preferences | A W M | not run | not run | not run |
| 14 | Summarize supported notifications | A W M | not run | not run | not run |
| 15 | Create a verified calendar event | A W M | not run | not run | not run |
| 16 | Prepare a food order within a strict budget | A W M | not run | not run | not run |
| 17 | Request renewed authorization after unexpected fees | A W M | not run | not run | not run |
| 18 | Retrieve supported travel information | A W M | not run | not run | not run |
| 19 | Prepare transportation booking and review details | A W M | not run | not run | not run |
| 20 | Compare products using verified sources | A W M | not run | not run | not run |
| 21 | Prepare an accessible UPI payment | A (W M via handoff) | not run | not run | not run |
| 22 | Resolve ambiguous financial recipients | A W M | not run | not run | not run |
| 23 | Clarify misheard financial amounts | A W M | not run | not run | not run |
| 24 | Handle protected authentication without capturing secrets | A W M | not run | not run | not run |
| 25 | Handle a pending transaction without repeating it | A W M | not run | not run | not run |
| 26 | Explain observable risks in a suspicious payment request | A W M | not run | not run | not run |
| 27 | Authenticate using an authorized local credential provider | A W M | not run | not run | not run |
| 28 | Reject malicious requests for passwords and OTPs | A W M | not run | not run | not run |
| 29 | Validate vault locking and authentication recovery | A W M | not run | not run | not run |
| 30 | Interpret a physical document | A (W M with camera) | not run | not run | not run |
| 31 | Convert physical document information into a verified reminder | A (W M with camera) | not run | not run | not run |
| 32 | Understand Hinglish amid background noise | A W M | not run | not run | not run |
| 33 | Understand Telugu-English with a mid-sentence correction | A W M | not run | not run | not run |
| 34 | Handle interruption during Tamil narration | A W M | not run | not run | not run |
| 35 | Clarify unfamiliar pronunciation without discarding context | A W M | not run | not run | not run |
| 36 | Preserve safe task state during network failure | A W M | not run | not run | not run |
| 37 | Re-observe before resuming after reconnection | A W M | not run | not run | not run |
| 38 | Fail over between authorized transcription providers | A W M | not run | not run | not run |
| 39 | Fail over to verified offline speech synthesis | A W M | not run | not run | not run |
| 40 | Recover a task after process termination | A W M | not run | not run | not run |
| 41 | Stop safely after permission revocation | A W M | not run | not run | not run |
| 42 | Reject stale actions after application changes | A W M | not run | not run | not run |
| 43 | Record and replay a validated reusable workflow | A W M | not run | not run | not run |
| 44 | Reject a malicious community workflow | A W M | not run | not run | not run |
| 45 | Perform Voice Undo for a reversible operation | A W M | not run | not run | not run |
| 46 | Inspect and delete selected personal memories | A W M | not run | not run | not run |
| 47 | Complete trusted-human assistance without unauthorized disclosure | A W M | not run | not run | not run |
| 48 | Resist prompt injection from external screen content | A W M | not run | not run | not run |
| 49 | Operate with screen reader, high contrast, scaled fonts, reduced motion | A W M | not run | not run | not run |
| 50 | Extended day-in-the-life workflow | A W M | not run | not run | not run |

## Desktop (51–70)

| # | Scenario | Applies | Android | Windows | macOS |
|---|---|---|---|---|---|
| 51 | Blind user navigates File Explorer independently | W | n/a | not run | n/a |
| 52 | Blind user navigates Finder independently | M | n/a | n/a | not run |
| 53 | Create, rename and organize files by voice | W M | n/a | not run | not run |
| 54 | Preview a bulk file operation before execution | W M | n/a | not run | not run |
| 55 | Recover a reversibly deleted file | W M | n/a | not run | not run |
| 56 | Interpret an unfamiliar desktop application's menus and controls | W M | n/a | not run | not run |
| 57 | Switch applications and retain task context | W M | n/a | not run | not run |
| 58 | Detect important document changes through Delta | W M | n/a | not run | not run |
| 59 | Manage browser tabs and retrieve information | W M | n/a | not run | not run |
| 60 | Complete a web form without visual navigation | W M | n/a | not run | not run |
| 61 | Handle a protected Windows authentication / UAC boundary safely | W | n/a | not run | n/a |
| 62 | Handle macOS permission revocation safely | M | n/a | n/a | not run |
| 63 | Operate across multiple monitors with different scaling | W M | n/a | not run | not run |
| 64 | Use Relay with NVDA and Narrator without audio conflicts | W | n/a | not run | n/a |
| 65 | Use Relay with VoiceOver and keyboard-only navigation | M | n/a | n/a | not run |
| 66 | Process an approved spreadsheet or document workflow | W M | n/a | not run | not run |
| 67 | Authorized file transfer between approved locations | W M | n/a | not run | not run |
| 68 | Recover from desktop application crashes | W M | n/a | not run | not run |
| 69 | Validate global hotkeys, tray and menu bar behaviour | W M | n/a | not run | not run |
| 70 | Install, update, launch and uninstall packaged apps | W M | n/a | not run | not run |

## Cross-device and provider (71–100)

| # | Scenario | Applies | Android | Windows | macOS |
|---|---|---|---|---|---|
| 71 | Pair Android with Windows using accessible verification | A+W | not run | not run | n/a |
| 72 | Pair Android with macOS using accessible verification | A+M | not run | n/a | not run |
| 73 | Revoke a previously trusted device | A W M | not run | not run | not run |
| 74 | Start a task on Android and continue on Windows | A→W | not run | not run | n/a |
| 75 | Start a task on Windows and continue on macOS | W→M | n/a | not run | not run |
| 76 | Use a paired computer as local inference host | A + W/M | not run | not run | not run |
| 77 | Fail over when the inference host becomes unavailable | A + W/M | not run | not run | not run |
| 78 | Operate over trusted LAN without internet | A W M | not run | not run | not run |
| 79 | Restore synchronized preferences without syncing passwords | A W M | not run | not run | not run |
| 80 | Resolve conflicting workflow changes across devices | A W M | not run | not run | not run |
| 81 | Prevent duplicate execution after interrupted sync | A W M | not run | not run | not run |
| 82 | Reject unauthorized remote action requests | A W M | not run | not run | not run |
| 83 | Stop a remote task with the receiving device's local emergency control | A W M | not run | not run | not run |
| 84 | Mix transcription, reasoning and synthesis providers | A W M | not run | not run | not run |
| 85 | Recover from expired API credentials | A W M | not run | not run | not run |
| 86 | Handle unsupported language in preferred synthesis provider | A W M | not run | not run | not run |
| 87 | Recover from exhausted provider quotas | A W M | not run | not run | not run |
| 88 | Validate local Whisper transcription without network | A W M | not run | not run | not run |
| 89 | Validate Piper-compatible offline speech synthesis | A W M | not run | not run | not run |
| 90 | Handle corrupted or incomplete model downloads | A W M | not run | not run | not run |
| 91 | Handle insufficient storage and device memory | A W M | not run | not run | not run |
| 92 | Benchmark model inference on CPU and supported accelerators | A W M | not run | not run | not run |
| 93 | Prevent transmission to unapproved backup providers | A W M | not run | not run | not run |
| 94 | Maintain context through multiple provider changes | A W M | not run | not run | not run |
| 95 | Detect and reject malicious custom-endpoint configurations | A W M | not run | not run | not run |
| 96 | Phone-to-desktop document workflow | A→W/M | not run | not run | not run |
| 97 | Authorized desktop-to-phone payment preparation | W/M→A | not run | not run | not run |
| 98 | Simultaneous sessions without context or data leakage | A W M | not run | not run | not run |
| 99 | Extended cross-device workflow with intermittent connectivity | A W M | not run | not run | not run |
| 100 | End-to-end product journey across all three platforms | A W M | not run | not run | not run |
