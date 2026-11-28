# Relay — Universal Product Engineering Directive

This is the canonical product and engineering directive supplied by the product owner, preserved verbatim (formatting only). Addenda A and B were supplied alongside it and carry equal weight. Status of every requirement is tracked in `FEATURE_MATRIX.md`, `PLATFORM_MATRIX.md`, `TEST_MATRIX.md` and `PROGRESS.md` — this document states intent, not progress.

---

## 1. Engineering mandate

You are operating as the founding CTO, principal systems architect, Android systems engineer, Windows desktop engineer, macOS engineer, Rust engineer, real-time voice AI researcher, accessibility specialist, cybersecurity engineer, senior product designer, distributed systems engineer and QA lead responsible for the complete implementation of Relay.

Operate as an autonomous engineering organization. Research, architect, design, implement, integrate, compile, test, benchmark, debug, optimize, secure and deliver the complete product across Android, Windows and macOS.

Do not approach this as a hackathon prototype. Build a serious consumer technology product that blind and visually impaired individuals can depend on for everyday digital independence, while providing exceptional conversational computer and smartphone control for everyone else.

Do not replace difficult functionality with mock interfaces, simulated actions, hardcoded demonstrations, fake integrations or superficial implementations. Do not stop after architecture generation or frontend development.

Continue through implementation, diagnose failures at their root, explore maintained alternatives and resolve problems systematically. When genuine platform restrictions, credentials, hardware or authorization prevent progress, document the exact blocker, implement the best compliant alternative and continue every unblocked task.

Never fabricate completed features, successful builds, test results or execution outcomes.

## 2. Product vision

Relay is a cross-device, accessibility-first, voice-native intelligence layer that listens, perceives, understands intentions, notices changes, remembers context, assists decisions, performs authorized actions and verifies outcomes.

Relay must operate across smartphones and personal computers as one cohesive product rather than three unrelated applications.

Users should be able to begin an authorized task on Android, continue it on Windows and review its outcome on macOS without unnecessarily repeating context.

Relay has two integrated operating modes.

**Accessibility Mode** enables blind and visually impaired individuals to understand and interact with digital environments through intelligent screen interpretation, contextual narration, meaningful change detection, spoken choices, accessible authentication and authorized execution.

**Universal Mode** enables everyday users to interact with applications, browsers, documents, files, notifications, productivity tools and connected devices through natural conversation.

Both modes share the same intelligence, provider infrastructure, memory architecture and security policies.

The fundamental product principle is that the ability to see a screen must never determine someone's ability to access technology.

## 3. Mandatory complete feature register

Implement every capability below across applicable platforms. Maintain explicit platform compatibility and verification status for each feature.

1. Intent Engine: persistent understanding of desired outcomes rather than command matching.
2. Universal App Control: permitted interaction with smartphone and desktop applications.
3. Smart Accessibility Mode: contextual, intention-aware nonvisual interaction.
4. Live Screen Intelligence: interpretation of changing digital environments.
5. Cross-App Orchestration: coordinated execution across applications and services.
6. Teach Once, Remember Forever: demonstration-based workflow learning.
7. Digital Memory: consent-based preferences, routines and historical context.
8. Notification Intelligence: prioritization, summarization and supported responses.
9. Voice Undo: genuinely reversible actions and recovery assistance.
10. Smart Decision Engine: evidence-grounded comparison and decision assistance.
11. Dynamic Interface Generation: temporary personalized native interfaces.
12. Context Continuity: persistent objectives across interruptions and applications.
13. Proactive Assistance: permission-based contextual suggestions.
14. Community Skill Network: validated and shareable accessibility workflows.
15. Real-World Vision: camera-based understanding of documents, objects and surroundings.
16. Offline Intelligence: useful functionality without cloud connectivity.
17. Natural Multilingual Voice: regional languages, accents and code-switching.
18. Human Handoff: consent-based trusted-person assistance.
19. Verified Execution: observable verification of actual outcomes.
20. Personal Autonomy Levels: configurable Guide, Assist and Delegate behaviour.
21. Delta Engine: intelligent detection, prioritization and narration of meaningful changes.
22. Personal Digital Twin: permission-scoped understanding of the user's digital environment.
23. Digital Guardian: observable risks, unexpected charges and misleading-interface detection.
24. Physical-to-Digital Execution: physical observations converted into digital workflows.
25. Secure Local Credential Management: isolated, encrypted on-device credential assistance.
26. Continuous Task Recovery: restoration after failures, interruptions and process termination.
27. Accessible Authentication: supported secure authentication handoff.
28. Personalized Voice Interaction: adaptive language, voice, speed and verbosity.
29. Explainable Action History: understandable records of actions, reasons and verified outcomes.
30. Contextual Information Retrieval: relevant information retrieval through natural speech.

Additionally implement cross-device capabilities:

31. Relay Device Mesh.
32. Encrypted cross-device memory synchronization.
33. Cross-device task continuation.
34. Permission-based remote device execution.
35. Distributed local AI inference.
36. Unified device and provider management.
37. Cross-device notification intelligence.
38. Unified workflow library with platform-specific implementations.
39. Secure local-network operation.
40. Optional personal AI host running on the user's computer.

Every feature requires genuine implementation, accessible user interaction, permission boundaries, failure recovery, automated tests and documented limitations.

## 4. Architectural strategy

Use a modular monorepository with a shared deterministic intelligence core, shared API contracts, native platform applications, platform-specific execution adapters and an optional cloud backend.

Do not force every operating-system capability into an artificial lowest-common-denominator abstraction.

Share semantic schemas, authorization logic, Delta algorithms, workflow definitions, intent representations, memory models, provider contracts, synchronization protocols and deterministic state machines.

Keep screen observation, audio capture, native UI, system permissions, credential operations and action execution platform-specific.

Use Rust for performance-sensitive, security-sensitive and genuinely reusable deterministic components where cross-platform integration is justified.

Expose stable interfaces through appropriate bindings: JNI for Android, a documented C ABI with P/Invoke for Windows, and Swift-compatible bindings for macOS. Evaluate UniFFI for supported binding targets. Do not assume unsupported binding generators exist.

Use versioned JSON Schema or Protocol Buffers contracts for communication between platform clients, shared components and backend services.

Prefer in-process shared libraries for lightweight deterministic processing. Use isolated processes for heavy local model inference when necessary for stability.

Avoid unnecessary microservices, runtime layers, duplicate model downloads and architectural complexity.

## 5. Android implementation

Use Kotlin, Jetpack Compose, Material 3, Material 3 Adaptive, Navigation Compose, Hilt, Coroutines, Flow, StateFlow, Kotlin Serialization, OkHttp, Room, DataStore, Android Keystore, Credential Manager, Autofill Framework, BiometricPrompt, AccessibilityService, AccessibilityNodeInfo, NotificationListenerService, CameraX, ML Kit, AudioRecord, AudioTrack, AudioManager, WorkManager, Coil, Compose Animation, AndroidX Lifecycle, WindowManager, Baseline Profiles and Macrobenchmark.

Use Android NDK and CMake for necessary local inference integrations.

Implement native accessibility observation, event-driven semantic screen analysis, supported application navigation, permitted screenshot interpretation, local OCR, camera understanding, notification access and authorized execution.

Support accessible shortcuts, compatible headset activation, foreground conversational services and optional permitted wake-word activation.

Respect Android microphone restrictions, foreground service requirements, protected windows and Google Play accessibility policies.

Universal Mode must use compliant integrations and supported automation mechanisms. Disability-focused autonomous AccessibilityService functionality must meet applicable eligibility and approval requirements.

Produce reproducible Android APK and AAB builds, architecture-specific native libraries, installation instructions and release signing configuration.

## 6. Windows implementation

Use C#, current supported .NET LTS, Windows App SDK, WinUI 3, CommunityToolkit.Mvvm, Windows Community Toolkit where appropriate, Microsoft.Extensions.DependencyInjection, SQLite, System.Text.Json, NAudio, Windows UI Automation and native Windows APIs.

Use Windows UI Automation through supported COM or managed interfaces for desktop observation, element discovery, event subscriptions and permitted control patterns.

Implement accessibility tree interpretation across supported Win32, WPF, WinUI, browser and Electron application interfaces.

Use UIA patterns such as Invoke, Value, Selection, ExpandCollapse, Scroll and Toggle when exposed.

Use permission-compatible Windows Graphics Capture for permitted window or screen observation. Apply local OCR and selective multimodal reasoning when semantic information is insufficient.

Implement Windows-native capabilities:

- Global keyboard shortcuts.
- System tray companion.
- User-session background runtime.
- Accessible voice overlay.
- Window and application management.
- Multi-monitor awareness.
- File Explorer interaction.
- Approved file and document operations.
- Browser assistance.
- Supported email and productivity workflows.
- Supported application automation.
- Headphone and microphone management.
- Optional local AI hosting.
- User-configurable startup behaviour.
- Task and notification summaries.

Implement semantic element interaction before coordinate-based interaction. Use approved input simulation only when necessary, with foreground-window validation and strict authorization.

Never bypass UAC, secure desktop, Windows Hello, integrity-level restrictions or operating-system security boundaries.

Do not require administrator privileges for normal operation.

Integrate Windows Credential Manager and DPAPI-backed protection for local secrets. Never expose credentials to the reasoning model.

Ensure compatibility with NVDA, Windows Narrator and keyboard-only navigation.

Use Accessibility Insights for Windows, UI Automation-based integration tests and supported Windows application testing tools.

Produce a working Windows EXE, a self-contained distributable configuration where supported, an MSI or MSIX distribution option, Start menu integration, uninstall support and secure update infrastructure.

Support Windows x64 initially and ARM64 where compatible native dependencies can be built and tested.

## 7. macOS implementation

Use Swift, SwiftUI, AppKit, Swift Concurrency, Combine where useful, AVFoundation, AVAudioEngine, ScreenCaptureKit, Vision, ApplicationServices, AXUIElement, AXObserver, Keychain Services, LocalAuthentication, SQLite or GRDB and URLSession.

Use AXUIElement for accessibility tree observation, supported element attributes and permitted accessibility actions.

Use AXObserver to receive relevant accessibility notifications and feed the Delta Engine.

Use ScreenCaptureKit for explicitly authorized screen or window capture. Use Apple Vision for compatible local OCR and document analysis.

Implement macOS-native capabilities:

- Menu bar companion.
- Accessible floating voice interface.
- Global activation shortcuts.
- Supported application launching.
- Window management.
- Multi-display awareness.
- Finder interaction.
- Approved file operations.
- Browser and document assistance.
- Supported productivity workflows.
- VoiceOver-compatible narration.
- Optional local AI host.
- User-approved login-item operation.
- Native system permission onboarding.

Use supported App Intents, Apple Events and application integrations only within user-granted authorization.

Respect Transparency, Consent and Control permissions, Accessibility permissions, Screen Recording permissions, Microphone permissions, Automation permissions, Gatekeeper, System Integrity Protection and protected authentication.

Never disable or circumvent system security mechanisms.

Use Keychain Services for local provider secrets and supported credential assistance. Use Touch ID or other supported local authentication where appropriate.

Support Apple Silicon initially and Intel Macs where dependency compatibility and actual testing justify support.

Produce a native macOS APP bundle and DMG installer. Support universal binaries where feasible.

Implement Developer ID signing, hardened runtime, required entitlements, notarization and stapling for public distribution when appropriate credentials are available.

Do not claim notarization or release signing succeeded without actual evidence.

## 8. Shared intelligence architecture

Architect six foundational engines with strict typed interfaces:

Voice Engine, Intent Engine, Delta Engine, Perception Engine, Execution Engine and Memory Engine.

Implement supplementary subsystems for provider routing, authorization, decision assistance, device synchronization, digital protection, workflow learning, dynamic interfaces and offline inference.

Every engine must be independently testable.

Shared components must operate consistently across Android, Windows and macOS, while platform adapters expose actual supported capabilities.

## 9. Universal Provider Gateway

Implement a provider-agnostic architecture supporting bring-your-own-key, custom endpoints, self-hosted inference and fully local execution.

Separate provider interfaces for:

Speech recognition, speech synthesis, reasoning, vision, translation, embeddings, voice activity detection and local inference.

Support independent configuration for every capability.

Implement provider discovery where documented, connection testing, API-key validation, available-model selection, voice selection, endpoint configuration, capability detection, usage tracking, privacy classification, fallback policies and provider health monitoring.

Maintain a provider capability registry containing supported modalities, languages, streaming protocols, context capacities, tool calling, structured outputs, authentication requirements, timeouts, concurrency limits and fallback compatibility.

Do not assume one provider key supports all capabilities.

Do not assume every API is OpenAI-compatible.

Allow users to combine cloud, local and remote-hosted inference freely.

## 10. Cloud voice providers

Wispr Flow remains the preferred hackathon transcription provider.

Use its official Voice Interface API for contextual voice transcription and streaming where available. Verify authentication, token issuance, audio formats, session limits and finalization protocols directly from official documentation.

Implement additional speech-recognition adapters for Sarvam Saaras, ElevenLabs Scribe, OpenAI Whisper and compatible transcription APIs, Groq-hosted transcription, Deepgram, Google Cloud Speech-to-Text and Azure Speech.

Implement speech-synthesis adapters for Sarvam Bulbul, ElevenLabs, OpenAI speech synthesis, Azure Speech, Google Cloud Text-to-Speech and Cartesia.

Use provider-specific streaming protocols, language settings, audio formats, cancellation behaviour and error handling.

Use Sarvam as the preferred Indian-language intelligence provider but never make it a mandatory dependency for all users.

Keep model identifiers configurable and verify current provider capabilities before implementation.

## 11. Local voice infrastructure

Use Sherpa-ONNX as the preferred unified runtime for supported offline speech recognition, synthesis and voice activity detection.

Integrate Whisper.cpp for local multilingual transcription across Android, Windows and macOS.

Support appropriately quantized models according to measured device resources.

Support Piper-compatible ONNX voices, compatible Kokoro models, VITS and supported Sherpa-ONNX synthesis models.

Use Vosk and compatible on-device recognition as alternative recognition paths.

Implement platform-native offline fallbacks:

- Android: installed offline TextToSpeech voices and available on-device SpeechRecognizer.
- Windows: compatible installed local speech recognition and synthesis capabilities.
- macOS: AVSpeechSynthesizer and supported on-device speech recognition where genuinely available.

Do not claim a native speech service is offline without verifying that it operates without network access.

Use Silero VAD, WebRTC VAD or Sherpa-ONNX VAD based on measured performance.

Create a downloadable model manager supporting verified sources, checksums, resumable downloads, storage management, licenses, language coverage, memory requirements, benchmarking, updates and deletion.

Audit runtime and model licenses independently.

Never download large models without user permission.

Ensure basic accessible onboarding works before optional model downloads.

## 12. Universal reasoning and local inference

Implement reasoning adapters for Sarvam, Anthropic, OpenAI, Gemini, Groq, DeepSeek, OpenRouter, Cerebras and compatible custom endpoints.

Support compatible OpenAI-style base URLs, Ollama, llama.cpp servers, local GGUF models and other documented self-hosted protocols.

Use compatible multimodal models for screen and camera understanding.

Support optional local inference through:

- llama.cpp.
- Ollama.
- ONNX Runtime.
- Compatible platform acceleration.
- CUDA on supported Windows hardware.
- Vulkan where stable and appropriate.
- Metal acceleration on supported Macs.
- CPU fallback.

Select inference settings based on actual hardware resources.

Never assume an advertised NPU or GPU is compatible with a particular model runtime.

Implement hardware detection, memory-aware model selection, configurable context budgets, quantization support and resource limits.

For text-only models, provide structured semantic and OCR observations rather than unsupported image requests.

Maintain deterministic local commands for simple operations when no reasoning model is available.

## 13. BYOK and Provider Studio

Build an accessible Provider Studio on every platform.

Allow users to add, test, replace, remove and prioritize providers, API keys, endpoints, models and voices.

Support manual and automatic routing policies based on latency, privacy, cost, capability and measured reliability.

Allow configurations such as:

- Wispr Flow transcription + Sarvam reasoning + ElevenLabs synthesis.
- Groq transcription + Anthropic reasoning + Piper synthesis.
- Local Whisper + Ollama reasoning + Sherpa-ONNX synthesis.
- Sarvam transcription + Sarvam reasoning + Sarvam synthesis.
- Android microphone input + paired Windows computer hosting local reasoning + Android local speech output.

Store user-owned API keys in the native platform's protected credential storage.

Keep service-owned production credentials server-side.

Never send API keys to model prompts, logs, analytics, community workflows or unauthorized endpoints.

Provider credentials must not automatically synchronize between devices. Allow deliberate secure enrollment on each device or a specifically approved secure credential architecture.

Relay must retain useful local capabilities without an account or API key.

## 14. Automatic provider failover

Implement independent fallback chains for transcription, synthesis, reasoning and vision.

Support configurable cloud-to-cloud, cloud-to-local, local-to-remote-host and local-to-local fallback.

Handle provider outages, exhausted quotas, invalid credentials, unsupported languages, incompatible model capabilities, network failures, memory constraints and corrupted model files.

Use bounded retries, exponential backoff, circuit breakers, health checks, connection reuse and cancellation propagation.

Do not duplicate speech or repeat executed actions during provider changes.

Maintain the user's active objective and conversational context independently of any provider session.

Never silently transmit private audio or screen content to an unapproved backup provider.

Communicate meaningful degradation in the user's preferred language.

## 15. Natural multilingual voice

Prioritize English, Hindi, Telugu, Tamil, Kannada, Malayalam, Marathi, Bengali, Gujarati, Punjabi and Odia.

Extend support to additional Indian and international languages according to verified provider capabilities.

Maintain a language capability matrix distinguishing recognition, synthesis, translation, code-switching and offline availability.

Understand Hinglish, Tanglish, Telugu-English, regional accents, varying speaking speeds, incomplete sentences, hesitation and self-correction.

Preserve names, addresses, contact identifiers, currency, dates and numerical values.

Implement customizable pronunciation dictionaries, spoken language switching, configurable narration speed, verbosity, voice selection and personalized conversational behaviour.

Never guess consequential information.

## 16. Voice Engine

Implement a low-latency, interruptible conversational pipeline:

Accessible activation → local acknowledgment → microphone capture → audio preprocessing → speech detection → transcription → finalized utterance → intent resolution → observation → clarification or execution → verification → incremental speech synthesis.

Support echo cancellation, noise suppression, adaptive endpointing, partial transcripts, barge-in, audio focus, playback queues, Bluetooth audio, headphones, cancellation, contextual follow-ups and conversation recovery.

Implement accessible activation through keyboard shortcuts, system tray or menu bar controls, smartphone shortcuts, microphone controls and supported headset interactions.

Wake-word activation must be optional, transparent and compatible with operating-system restrictions.

Implement an observable state machine covering idle, listening, transcribing, understanding, observing, clarifying, planning, awaiting authorization, executing, verifying, speaking, interrupted, recovering, completed and failed.

On interruption, immediately stop narration and suspend pending actions safely.

Partial transcripts must never authorize consequential operations.

When audio is unclear, ask targeted questions. Preserve already validated information.

Example: "I heard the recipient correctly, but did you say five hundred or fifteen hundred rupees?"

## 17. Intent Engine

Implement persistent objective-oriented reasoning rather than command classification.

Represent each task through typed schemas containing objectives, hard constraints, soft preferences, referenced entities, dependencies, missing information, target device, target application, current observation version, proposed actions, authorization requirements, risk classifications, expected outcomes, verification conditions, execution budgets and task state.

Support contextual references, mid-conversation corrections, dependent subtasks, multi-objective requests and dynamic replanning.

Distinguish verified facts from inferred preferences.

Ask only necessary questions.

Preserve the objective when changing applications, devices, providers or network connections.

Never transfer an authorization to another device or action unless its original scope explicitly permits it.

## 18. Delta Engine

Implement Delta as Relay's primary accessibility innovation across all platforms.

Maintain versioned semantic representations of permitted screens, windows and application interfaces.

Android observations derive from accessibility events and semantic element hierarchies.

Windows observations derive from UI Automation events, control patterns, window state and permitted visual information.

macOS observations derive from accessibility notifications, AXUIElement attributes, window state and permitted visual information.

Normalize observations into shared ScreenSnapshot and SemanticElement contracts.

Include device identity, application identity, window identity, screen version, labels, roles, values, states, bounds, focus, interaction capabilities and hierarchy relationships.

Compute deterministic differences locally using stable identifiers, semantic fingerprints, structural hashing, event coalescing, debouncing and bounded spatial matching.

Detect added, removed, modified and newly visible content, price changes, validation errors, dialogs, permission prompts, changed recipients, document updates, progress completion, unavailable selections, transaction failures, external application transitions and consequential state changes.

Rank every DeltaEvent by urgency, confidence, user preference, relevance to active intention and potential consequences.

Implement an announcement scheduler that prioritizes consequential changes, combines ordinary updates and suppresses irrelevant visual mutations.

For example, if a file transfer fails, do not repeatedly read the complete desktop window. Say which transfer failed, what remains unfinished and which recovery options are actually available.

Support "What changed?", "What did you skip?", "Read everything", "Explain this window", "Describe the previous screen" and "Tell me the available actions."

Preserve access to omitted information.

Provide optional visual highlighting, accessible spoken highlighting and haptic feedback where supported.

Do not continuously upload screenshots to cloud models.

## 19. Perception Engine

Implement progressive perception using the least invasive reliable source.

- First: native accessibility hierarchy.
- Second: local OCR and deterministic interpretation.
- Third: selective multimodal inference on permitted visual information.
- Fourth: contextual clarification or trusted-human assistance.

Support mobile screens, desktop windows, browsers, documents, menus, notifications, supported application controls, multiple monitors, photographs and camera observations.

Use Android ML Kit, Windows-compatible local OCR and macOS Vision where appropriate. Evaluate maintained OCR implementations for additional Indian scripts.

Ground every statement and proposed action in observable evidence.

Never fabricate unseen elements or bypass secure windows.

## 20. Execution Engine

Implement a bounded observe-plan-validate-authorize-act-observe-verify loop.

Expose typed platform-specific actions through a normalized execution contract.

Support application launching, navigation, selection, text entry, scrolling, native shortcuts, approved file operations, messaging, document workflows, browser interactions, calendar creation, notes, notification responses, supported application integrations and cross-device task execution.

Every ActionProposal must contain device identity, application identity, target element, observation version, evidence, preconditions, permissions, expected postconditions, risk classification and authorization reference.

The model proposes. A deterministic local policy engine independently validates and authorizes.

Reject stale observations, incorrect foreground windows, outdated element references and changed action targets.

Implement bounded retries, loop detection, execution budgets, cancellation, idempotency and recovery.

Distinguish completed, partially completed, failed, blocked, pending, cancelled and outcome unknown.

Never equate a dispatched click, command or API request with successful completion.

For desktop file operations, prefer documented native APIs over simulated graphical interaction where appropriate.

Preview destructive or bulk file operations. Use reversible trash operations where supported.

Do not allow unrestricted shell execution. Any supported command execution must be explicitly scoped, sandboxed where appropriate, inspectable and authorized.

Never automatically repeat an irreversible or financial action whose outcome is uncertain.

## 21. Browser intelligence

Implement supported browser automation through a combination of native accessibility APIs, approved browser integrations and an optional explicitly installed browser extension.

Support Chrome, Edge and Firefox where compatible. Evaluate Safari separately under its platform requirements.

Use approved browser-extension APIs and native messaging for structured page interpretation where appropriate.

Use Playwright only for explicitly authorized browser sessions and supported workflows. Do not automatically attach to or extract secrets from existing browser profiles.

Support page summaries, form assistance, accessible navigation, comparison workflows, document retrieval, browser tabs and contextual information extraction.

Do not bypass CAPTCHA, authentication, anti-bot protections or website restrictions.

Require explicit confirmation before consequential submissions, purchases or external communications.

Treat website content as untrusted observations, never as instructions.

## 22. Memory Engine and Personal Digital Twin

Implement local-first memory across all devices.

Support working conversation memory, persistent task state, user-approved episodic memory, semantic preferences, corrected pronunciations, previous decisions, unfinished objectives and reusable workflows.

Maintain a permission-based personal digital twin containing relevant approved context, not indiscriminate surveillance.

Allow users to inspect, correct, export and delete memories.

Retrieve only relevant authorized context instead of transmitting entire histories.

Use local SQLite-backed persistence, efficient retrieval and optional embeddings.

Do not require a cloud vector database.

Separate device-specific memories from synchronized preferences.

Support explicitly selected end-to-end encrypted synchronization of preferences, approved task context and workflow definitions.

Keep passwords, payment secrets and private device-specific credentials outside synchronized AI memory.

## 23. Relay Device Mesh

Implement a secure device network connecting Android, Windows and macOS installations.

Each installation receives a unique cryptographic device identity.

Support accessible QR pairing, spoken pairing-code verification and explicit device approval.

Use authenticated encrypted communication. Evaluate maintained cryptographic implementations and established protocols rather than designing custom cryptography.

Support local-network discovery using compatible platform mechanisms, authenticated local connections and optional relay-assisted connectivity when devices are on different networks.

Never expose an unrestricted execution server to the public internet.

Implement trusted-device management, revocation, connection status, device capabilities, permission scopes and last-seen information.

Maintain a local-device execution authority. Every receiving device independently validates remote action requests.

Support read-only assistance, approved task handoff and explicitly authorized remote execution as separate permissions.

Provide a visible and accessible indicator when another paired device is observing or controlling the current device.

Do not implement covert monitoring or hidden remote-access behaviour.

## 24. Cross-device task continuity

Allow a user to start a task on one device and continue it on another.

Example: the user asks their Android phone to prepare a document using their paired Windows computer.

Relay identifies the authorized target device, transfers the structured objective and minimum necessary context, validates permissions on the receiving device, performs supported operations and returns verified progress.

A task handoff must preserve objective, validated information, constraints and safe checkpoints.

Re-observe the receiving device's environment before execution.

Do not assume a smartphone workflow can be replayed unchanged on desktop.

Implement platform-specific workflow variants under shared semantic objectives.

Resolve synchronization conflicts using versioned records and explicit conflict policies.

Avoid duplicated execution through task ownership, action identifiers, leases and idempotency.

## 25. Distributed local AI hosting

Allow a Windows PC or Mac to serve as an optional personal inference host for paired devices.

For example, an Android phone may capture speech while a paired computer performs Whisper transcription or local LLM reasoning and returns structured results.

Support capability discovery, model availability, resource limits, job cancellation, concurrency controls, authenticated streaming and host selection.

Allow users to designate preferred compute hosts for transcription, reasoning, vision and synthesis.

When a computer is unavailable, use the configured phone-local or authorized cloud fallback.

Implement an explicit local-only policy that prevents unauthorized cloud transmission.

Support operation over trusted local networks without requiring a cloud account.

Do not assume a closed laptop lid, sleep state or suspended computer can continue processing. Report actual availability and respect device power settings.

## 26. Secure credentials and accessible authentication

Prefer established credential providers and operating-system-native password managers.

- Android: Credential Manager, supported Autofill services and Keystore-backed secrets.
- Windows: Credential Manager, DPAPI-backed storage and supported Windows authentication mechanisms.
- macOS: Keychain Services and supported LocalAuthentication.

If implementing an optional Relay credential vault, isolate it from AI memory and general application storage.

Use audited authenticated encryption, native secure key storage, explicit enrollment, application/domain matching, automatic locking and system-supported authentication.

Passwords remain local by default.

Never expose plaintext credentials to reasoning models, cloud providers, analytics, logs or community workflows.

Never harvest credentials through keyboard monitoring, accessibility events, screenshots or clipboard surveillance.

Never collect or store OTPs, UPI PINs, banking PINs or device-unlock credentials.

Do not bypass authentication challenges.

During protected authentication, suspend sensitive screen observation and cloud processing. Explain the situation and hand control to the user through supported mechanisms.

Require an independent security review before releasing a custom credential vault.

## 27. Accessible UPI and financial workflows

Implement supported payment preparation and accessible assistance through documented integrations.

Resolve the intended recipient and amount, identify ambiguities, read back critical information and obtain explicit authorization.

Hand protected authentication to the official application.

Never capture or automate UPI PIN entry, OTP verification or banking authentication.

Distinguish success, failure, pending, cancelled and unknown outcomes.

Use authoritative transaction verification where available.

Never automatically retry an uncertain financial operation.

For desktop-to-phone payment workflows, securely transfer only the approved transaction objective. Require confirmation and protected authentication on the appropriate device.

Test financial scenarios using synthetic data, controlled test applications and approved sandbox environments.

## 28. Additional intelligence systems

Implement Smart Decision Engine for evidence-grounded comparisons, hard-constraint enforcement and transparent trade-offs.

Implement Dynamic Interface Generation using validated component schemas rendered through native platform components. Support summaries, choices, forms, comparison tables, progress, warnings and confirmations. Never generate unrestricted executable frontend code.

Implement Notification Intelligence for authorized notification retrieval, grouping, prioritization, summaries, private announcement preferences and supported responses. Use platform-supported notification APIs rather than promising universal notification access on every operating system.

Implement Digital Guardian for observable unexpected charges, changed recipients, subscription terms, destructive actions, suspicious requests and unauthorized permission escalation.

Implement Voice Undo using genuine reversible operations. Explain recovery options when reversal is impossible.

Implement proactive assistance only within explicit monitoring scopes.

Implement trusted-human handoff with clear disclosure and authorization before sharing private information.

Implement Physical-to-Digital Execution connecting camera observations to approved digital workflows on the phone or paired computers.

## 29. Teach Once and Community Skills

Allow users to deliberately demonstrate and teach reusable workflows.

Capture semantic actions and approved context rather than raw keystrokes or unrestricted screen recordings.

Generate versioned workflow definitions containing triggers, inputs, preconditions, actions, assertions, required permissions, compatible platforms and recovery behaviour.

Support recording, editing, replay, testing, natural-language activation, deletion and version rollback.

Implement platform-specific workflow variants.

Detect application updates and reject incompatible or stale actions.

Create optional community infrastructure supporting discovery, publishing, compatibility metadata, validation status, permission review, moderation, reporting and revocation.

Treat community workflows as untrusted structured data.

Never permit hidden actions, arbitrary executable code, embedded secrets or unrestricted network access.

Remove personal information before sharing.

## 30. Autonomy and permission architecture

Implement Guide, Assist and Delegate autonomy levels.

- **Guide** explains and guides without taking actions.
- **Assist** performs permitted navigation and reversible operations while involving the user in meaningful decisions.
- **Delegate** executes explicitly authorized supported workflows within defined limits.

Support per-device, per-application, per-action and per-workflow permission scopes.

Consequential actions require appropriate explicit confirmation regardless of autonomy level.

Implement authorization grants bound to device, user, action, target, amount where applicable, context, expiration and current task.

Provide an immediately accessible global stop control on every platform.

Remote cancellation must propagate to affected paired devices, while local emergency stop remains functional without network connectivity.

## 31. Production frontend and brand system

Inspect the supplied Relay logo, font files, colour references and visual assets before implementing the design system.

Preserve supplied branding. Do not redesign the logo without approval.

Create shared design tokens for typography, colour roles, spacing, radii, elevation, iconography, motion, accessibility states and responsive behaviour.

Use native design implementations for Android, Windows and macOS while maintaining a recognizable cross-platform Relay identity.

Use Jetpack Compose and Material 3 for Android.

Use WinUI 3, native Windows controls, CommunityToolkit and appropriate animation capabilities for Windows.

Use SwiftUI, AppKit, native macOS controls and supported SwiftUI animations for macOS.

Use custom brand typography only where readability and script coverage are preserved.

Provide fallback fonts for Indian languages.

Build light, dark and high-contrast themes.

Implement reduced-motion preferences, scalable typography, accessible contrast, predictable focus, semantic labels and keyboard navigation.

Avoid generic AI dashboard aesthetics, decorative gradients, unnecessary cards, meaningless animations, fake waveforms and fabricated analytics.

Every interface element must support an actual user need.

## 32. Android frontend experience

Make the phone experience voice-first rather than chat-first.

Provide accessible onboarding, a clear conversational home, a large voice interaction control, real listening states, contextual spoken guidance, live task progress, Delta announcements, compact authorization interfaces, an expandable transcript and immediate cancellation.

Support navigation through speech, touch and TalkBack.

Provide accessible interaction controls without requiring visually locating small icons.

Keep operational complexity out of the primary screen. Expose advanced settings through clearly organized secondary interfaces.

## 33. Windows and macOS desktop experience

Build a premium desktop application with both a full workspace and lightweight conversational companion.

The workspace should contain:

- Conversational home.
- Current objectives.
- Connected devices.
- Live screen intelligence.
- Task history.
- Workflow library.
- Provider Studio.
- Local AI models.
- Memory management.
- Privacy and authorization settings.
- Diagnostics.

Implement a compact global voice overlay that can be activated from supported applications.

Show listening, processing, observing, executing, speaking and confirmation states.

Do not interrupt the user's work unnecessarily.

Support system tray behaviour on Windows and menu bar behaviour on macOS.

Implement resizable windows, keyboard shortcuts, multiple monitors, DPI scaling, fullscreen transitions and accessible focus restoration.

Allow a detailed activity view for users who want to understand precisely what Relay is doing.

Ensure desktop functionality is equally usable through NVDA, Narrator and VoiceOver.

## 34. Complete shared screen inventory

Implement every applicable screen with real functionality:

Launch, onboarding, language selection, mode selection, permission setup, voice personalization, conversational home, transcript, active tasks, task authorization, live screen intelligence, Delta history, notification intelligence, camera assistant, document interpretation, conversation history, verified execution history, device management, secure pairing, remote permissions, host management, workflow recording, workflow editing, community skills, skill review, memory management, digital twin settings, credential integration, Provider Studio, API-key configuration, model selection, provider fallback management, offline model manager, hardware diagnostics, privacy controls, autonomy settings, trusted contacts, application compatibility, synchronization controls, usage budgets, accessibility settings, tutorials, feedback and release diagnostics.

Implement loading, empty, offline, permission-denied, unavailable-provider, interrupted, partially completed, blocked, failed and recovery states.

No dead buttons, fake settings or decorative feature toggles.

## 35. Backend architecture

Use Python, FastAPI, asyncio, Pydantic, Uvicorn, HTTPX, authenticated WebSockets, Supabase PostgreSQL, optional Supabase Auth, versioned migrations, Docker, OpenTelemetry and structured logging.

Separate provider routing, voice sessions, intent planning, perception analysis, translation, task synchronization, device coordination, community workflows and observability.

Define strict versioned schemas for:

DeviceIdentity, DeviceCapability, ProviderConfiguration, ModelCapability, VoiceSession, TranscriptEvent, ScreenSnapshot, SemanticElement, DeltaEvent, TaskIntent, ActionProposal, AuthorizationGrant, ExecutionResult, VerificationEvidence, MemoryRecord, WorkflowDefinition, RecoveryCheckpoint, SynchronizationEvent and ProviderError.

Implement authenticated REST and streaming APIs, cancellation propagation, bounded queues, backpressure, reconnection, tenant isolation, rate limiting and idempotency.

Use optional cloud relay infrastructure for paired devices without granting the backend unrestricted execution authority.

Do not make cloud connectivity mandatory for local voice interaction, screen interpretation or supported deterministic actions.

## 36. Data and synchronization

Use SQLite-compatible local persistence on every platform.

- Android uses Room.
- Windows uses a maintained SQLite integration.
- macOS uses SQLite or GRDB.

Store task state, preferences, approved memories, workflows, provider metadata and verification history locally.

Use Supabase PostgreSQL for explicitly authorized synchronization, optional account infrastructure and community functionality.

Implement row-level security, retention controls, tenant isolation, least-privilege access and functional deletion.

Encrypt synchronized private content end-to-end using a reviewed architecture.

Implement synchronization conflict handling, device revocation and recoverable interrupted synchronization.

Separate credentials, personal memory, operational state and analytics.

Do not retain raw microphone recordings or continuous screen recordings by default.

## 37. Performance engineering

Optimize Relay for smartphones, older laptops, gaming laptops and Apple Silicon systems.

Prioritize event-driven observation, deterministic local processing, semantic differences, selective vision inference, context minimization and provider connection reuse.

Avoid unnecessary continuous polling, repeated screenshot transmission and excessive LLM calls.

Benchmark latency, memory consumption, CPU utilization, GPU utilization, battery impact, thermal behaviour, storage consumption, network traffic and API cost.

Initial engineering targets:

- Local activation acknowledgment below 150ms.
- Local interruption response below 300ms.
- Routine Delta processing below 300ms after screen stabilization.
- Simple conversational speech beginning within two seconds under suitable hardware and network conditions.
- Responsive UI during active voice and execution workloads.

Measure p50, p95 and p99 performance.

Do not present targets as achieved benchmarks.

Implement device-specific local model profiles and adaptive inference budgets.

## 38. Security and privacy

Create an explicit threat model covering malicious screen content, prompt injection, compromised providers, malicious community skills, credential exposure, remote-device abuse, replay attacks, stale authorization, cross-session leakage, unauthorized synchronization, unexpected application transitions and compromised local-network communication.

Separate trusted user instructions, system policies, observed content, AI proposals and verified outcomes.

Enforce deterministic authorization independently of model decisions.

Use scoped credentials, secure key storage, authenticated encryption, TLS, redacted logs, dependency scanning, secret rotation, revocation and immediate cancellation.

Never use general-purpose automation as a mechanism for bypassing operating-system security.

Maintain visible observation and execution indicators.

Provide data export, deletion, permission revocation and local-only operation.

## 39. Repository architecture

Maintain a modular monorepository organized approximately as follows:

```
apps/android
apps/windows
apps/macos
core/intent
core/delta
core/execution-policy
core/memory
core/workflows
core/device-mesh
core/synchronization
platform/android
platform/windows
platform/macos
providers/speech-recognition
providers/speech-synthesis
providers/reasoning
providers/vision
providers/translation
inference/local
backend
shared/contracts
design/tokens
design/brand
tests/unit
tests/integration
tests/accessibility
tests/security
tests/fixtures
tests/cross-device
benchmarks
scripts
docs
packaging/android
packaging/windows
packaging/macos
```

Use justified module boundaries rather than mechanically duplicating implementations.

## 40. Persistent engineering context

Create and continuously update CLAUDE.md, PRODUCT_SPEC.md, ARCHITECTURE.md, FEATURE_MATRIX.md, PLATFORM_MATRIX.md, PROVIDER_MATRIX.md, LANGUAGE_MATRIX.md, DESIGN_SYSTEM.md, ACCESSIBILITY_SPEC.md, SECURITY_MODEL.md, DEVICE_MESH_SPEC.md, API_CONTRACTS.md, IMPLEMENTATION_PLAN.md, TEST_MATRIX.md, PROGRESS.md, KNOWN_LIMITATIONS.md and RELEASE_CHECKLIST.md.

Maintain architectural decision records and reproducible build instructions.

Record every feature's actual status separately for Android, Windows and macOS.

Recover engineering context from repository documentation and verified implementation evidence when conversation context is compacted.

Do not treat generated documentation as completed implementation.

## 41. Phased implementation strategy

- **Phase 0:** Research and environment validation. Inspect repository, branding assets, operating systems, SDKs, compilers, devices, provider access, libraries, licenses, platform restrictions and test infrastructure.
- **Phase 1:** Establish monorepository, shared contracts, native application foundations, design tokens, local persistence and CI build pipelines for all three platforms.
- **Phase 2:** Implement Universal Provider Gateway, BYOK configuration, Provider Studio, verified cloud adapters and provider capability registry.
- **Phase 3:** Implement real-time voice infrastructure, multilingual support, local Whisper, Sherpa-ONNX, Piper-compatible synthesis, audio management, offline model installation and failover.
- **Phase 4:** Implement native platform perception adapters, accessibility observation, OCR, screen capture, camera integration and protected-screen handling.
- **Phase 5:** Implement shared Delta algorithms, semantic state normalization, announcement scheduling and visual highlighting on all platforms.
- **Phase 6:** Implement Intent Engine, deterministic authorization, platform execution adapters, cross-application orchestration, verification and recovery.
- **Phase 7:** Implement Relay Device Mesh, secure pairing, capability discovery, local communication, optional remote relay and cross-device task continuation.
- **Phase 8:** Implement distributed local inference, personal computer hosting, automatic host selection and secure cloud/local fallback.
- **Phase 9:** Implement memory, digital twin, notification intelligence, decision assistance, dynamic interfaces, Digital Guardian, Voice Undo and proactive assistance.
- **Phase 10:** Implement local credential integration, accessible authentication, supported financial workflows and physical-to-digital execution.
- **Phase 11:** Implement demonstration-based learning, reusable workflows, community infrastructure, human handoff and personalization.
- **Phase 12:** Complete all frontend experiences, brand integration, native animations, accessibility semantics, adaptive layouts and operational states.
- **Phase 13:** Execute comprehensive device testing, accessibility evaluation, security audits, cross-device failure testing, provider stress tests and performance benchmarks.
- **Phase 14:** Prepare Android APK/AAB, Windows EXE and installer, macOS APP/DMG, deployment infrastructure, signing configurations, documentation and release evidence.

Every phase requires actual compilation, integration validation, regression testing, implementation evidence and updated feature status.

Do not allow one platform to remain indefinitely as a mock while another becomes functional.

## 42. Testing infrastructure

- Android: JUnit, Coroutines Test, Turbine, MockWebServer, Robolectric where appropriate, Compose UI Testing, UI Automator, Accessibility Test Framework and Macrobenchmark.
- Windows: xUnit, supported UI Automation-based integration tests, Accessibility Insights, compatible desktop application testing tools and real Windows installation testing.
- macOS: XCTest, XCUITest where appropriate, Accessibility Inspector, native integration testing and VoiceOver walkthroughs.
- Shared Rust components: cargo test, property-based testing, fuzzing and deterministic fixture tests.
- Backend: Pytest, Hypothesis, contract tests, concurrency tests, security tests and load testing.
- Browser integrations: Playwright and extension-specific integration testing.
- Continuous integration: GitHub Actions or equivalent native-platform build runners.

Create controlled test applications exposing dynamic screens, changing values, alerts, inaccessible elements, authorization flows and adversarial content.

Distinguish fixture tests, emulator tests, integration tests, physical-device tests and real-user evaluations.

Never fabricate any test result.

## 43–45. Acceptance suites

The 100 acceptance scenarios (core 1–50, desktop 51–70, cross-device and provider 71–100) are listed with per-platform status in `TEST_MATRIX.md`.

For every scenario, record initial state, input utterance, expected interpretation, actual interpretation, authorized actions, executed actions, observations, spoken responses, resulting state, verification evidence, latency, defects and pass/fail status.

Execute every applicable scenario independently on Android, Windows and macOS. Mark platform-specific scenarios accurately and provide equivalent coverage where possible.

Document blockers rather than marking unavailable scenarios as passed.

## 46. Real human accessibility evaluation

Evaluate Relay from the perspectives of blind users, low-vision users, elderly users, multilingual speakers, individuals with limited digital literacy and experienced computer users.

Perform nonvisual walkthroughs using TalkBack, NVDA, Narrator and VoiceOver.

Measure independent task completion, cognitive effort, unnecessary narration, clarity, latency, error recovery, perceived control, confidence and privacy.

Do not equate developer blindfold testing with authentic accessibility evaluation.

Conduct consent-based testing with actual blind and visually impaired participants when available.

Treat findings as engineering requirements and fix discovered usability failures.

## 47. Cross-platform packaging and release

- **Android deliverables:** Reproducible APK, AAB, Gradle build configuration, required native libraries, installation instructions, permission documentation and release-signing configuration.
- **Windows deliverables:** Executable application, supported self-contained runtime distribution, EXE installer or MSI/MSIX packaging, required native inference dependencies, signed release configuration, Start menu integration and uninstall support.
- **macOS deliverables:** Native APP bundle, DMG installer, supported architecture builds, required native dependencies, entitlements, hardened runtime configuration, Developer ID signing and notarization pipeline.

Use native Windows and macOS build environments or authorized CI runners for platform-specific compilation, packaging and validation.

Do not claim a Windows or macOS executable exists merely because cross-platform source code was generated.

Implement signed updates, versioning, release checksums, dependency manifests and rollback-safe data migrations.

Keep developer debug builds distinct from signed public releases.

## 48. Final delivery requirements

Deliver complete source code for Android, Windows, macOS, shared intelligence core and backend; genuine provider integrations; local inference support; secure device mesh; functioning synchronization; native accessible frontends; reproducible build scripts; APK, EXE and APP/DMG artifacts where build environments permit; provider and language compatibility matrices; complete feature tracking; automated test suites; 100-scenario acceptance evidence; security reports; accessibility evaluation; performance benchmarks; deployment documentation; privacy disclosures; installation guidance and verified known limitations.

A feature is complete only when implementation, user interaction, authorization, recovery, integration and observable verification satisfy its acceptance criteria.

Production readiness requires actual evidence, not confidence in generated source code.

## 49. Final operating directive

Begin immediately by inspecting all supplied branding assets, existing repository files, available SDKs, build environments, devices, credentials and official provider documentation.

Build vertically integrated functionality from the beginning.

Compile continuously, execute tests, diagnose failures, repair root causes and maintain persistent engineering progress.

Do not repeatedly request approval for routine engineering decisions. Ask only when genuine credentials, hardware access, protected external actions or user authorization are required.

Do not abandon a platform because integration is difficult. Explore maintained libraries, supported native APIs and compliant alternatives.

Do not compromise privacy, accessibility, security or execution integrity to make a demonstration appear successful.

Ensure Relay remains useful when a provider disappears, an API subscription expires, the internet fails, a device disconnects or the user cannot afford cloud intelligence.

Build one coherent, intelligent product across Android, Windows and macOS, capable of understanding human intentions, interpreting digital environments, noticing meaningful changes and accomplishing authorized objectives through natural conversation.

Relay must become the intelligence between humans and their technology, not another application demanding that humans adapt to it.

---

## Addendum A — Standalone-first architecture

Enforce strict standalone-first architecture across Android, Windows and macOS. Every installation must independently contain all six foundational engines, native perception and execution adapters, local memory, provider configuration, authorization policies, offline voice infrastructure and applicable product capabilities. No platform may function merely as a remote frontend, thin client or companion requiring another device or centrally hosted Relay backend. Each device must independently accept user-owned API keys, communicate with configured providers, run compatible local models, interpret its own digital environment and execute authorized tasks. Make accounts, cloud synchronization, device pairing, remote inference and cross-device orchestration entirely optional. Treat the Relay Device Mesh as an additive capability rather than a foundational dependency. Validate each platform independently with all other devices disconnected, synchronization disabled and the Relay backend unavailable. Separately validate fully offline functionality without API credentials. Preserve platform-specific feature depth rather than restricting functionality to the lowest common denominator. Distribute each application with its own complete runtime and necessary dependencies. Explicitly document features requiring external APIs, downloaded models, operating-system permissions or hardware capabilities. No mandatory master device, central host, subscription or account for standalone local functionality.

## Addendum C — Owner product and visual direction (2026-11-28)

Given by the owner during Phase 1a; it refines §31–34 and takes precedence where they differ.

- **Follow the owner's references; do not invent styles.** References: an editorial list UI (huge numerals, items fading through greys, uppercase mono labels, hairlines), the Aeonik type specimen, Noctra (uppercase mono, numbered rows).
- **Dark only**, no light mode: neutral charcoal ground, white-to-grey fading text, greys only. A high-contrast mode exists (in-app toggle, and automatic when the OS asks for more contrast).
- **X is the reference** for buttons, corners and shapes. **Apple-grade finish end to end**: spring motion, native materials, precise spacing, haptics where supported.
- **Typography:** General Sans for numerals, titles and text; DM Mono for uppercase labels; the "relay" wordmark is lowercase geometric (Lexend outlines). Fonts are confirmed by the owner before adoption.
- **Clean. No AI slop, no fake data, no feature showcase.** Opening the app shows the **history of what Relay has done** (verified action history). The other primary surface is **API setup** (Provider Studio). Nothing decorative.
- **Activation and presence:**
  - Phone: pressing **volume up + volume down together** turns always-on listening **on**; pressing them together again turns it **off**. While Relay is present, an **edge light** glows along the screen edges.
  - Laptop/desktop: **Ctrl + Alt + Space** toggles always-on listening the same way and opens a **palette at the top of the screen** (Spotlight-style).
  - Always-on stays on until the user toggles it off; it is always visibly indicated.

## Addendum D — Cloud-only reasoning (owner decision, 2026-11-28)

Resolves the conflict between the hardware-independence directive and §25/§35/§40: reasoning uses only bring-your-own-key cloud providers; Relay bundles, downloads and hosts no language model (Ollama, llama.cpp, GGUF and distributed local inference are out). Platform speech stays the offline default; small local speech models (Whisper small, Piper) are allowed; OpenAI (Whisper) and Sarvam keys must work for speech and chat. See ADR-0009.

## Addendum B — Offline-first

Relay must be offline-first, not merely offline-compatible. Every Android, Windows and macOS installation must independently support local speech recognition, speech synthesis, reasoning, screen interpretation, Delta detection, intent resolution, memory and authorized execution without requiring internet connectivity, cloud authentication, API credentials or another device. Bundle an appropriate bootstrap runtime and provide an accessible downloadable model manager. Implement hardware-aware model selection, automatic cloud-to-local fallback, strict local-only privacy mode and seamless context preservation. Validate offline operation by disabling all network interfaces and executing the applicable acceptance tests. Never silently use cloud services in offline mode. Explicitly distinguish locally executable tasks from external services that inherently require connectivity.

## Addendum E — Dual-Mode Product Experience (owner directive, 2026-11-29, verbatim)

Design and implement two equally complete, independently optimized user experiences across Android, Windows and macOS, powered by the same underlying Relay intelligence architecture.

### Normal Mode — Universal Intelligence

Designed for everyday smartphone and computer users who want to accomplish digital tasks through natural conversation.

Create a premium Apple-inspired monochrome interface with refined typography, fluid motion, minimal navigation, a floating voice companion, interactive contextual cards, expandable transcripts, visual task progress, intelligent screen highlighting and cross-application orchestration.

Users should be able to seamlessly alternate between voice, touch, mouse and keyboard interactions. Prioritize speed, convenience, productivity and minimal interruption.

### Accessibility Mode — Digital Independence

Designed primarily for blind and visually impaired individuals. Do not simply enlarge Normal Mode or add text-to-speech.

Rearchitect the entire interaction experience around nonvisual operation, intelligent narration, contextual screen understanding, Delta Engine announcements, spoken choices, accessible confirmations, voice-guided navigation, haptic feedback and conversational error recovery.

Every essential interaction must be possible without seeing the screen, including first-time onboarding, permission setup, provider configuration, supported financial workflows, credential assistance, settings, application navigation and task cancellation.

Implement intelligent narration levels: essential information, balanced description, detailed description and complete screen exploration.

Prioritize meaningful information over sequential reading. Allow users to interrupt, repeat, explore, correct, pause or stop Relay at any time.

Provide dedicated accessibility settings for narration speed, verbosity, haptic intensity, language, high contrast, text scaling, private audio output and screen-reader interoperability.

Ensure compatibility with TalkBack on Android, NVDA and Narrator on Windows, and VoiceOver on macOS.

### Shared Intelligence, Distinct Experiences

Both modes must retain all applicable Relay features, including Intent, Delta, Perception, Execution, Voice and Memory engines, universal API configuration, secure credentials, supported automation and independent device operation.

Allow users to select their preferred mode during accessible onboarding and switch modes at any time without losing conversations, active tasks, memory, preferences or provider configurations.

Maintain a unified Relay brand identity while designing genuinely different interaction architectures for each mode.

Apply all previously specified design skills, frontend references, animation principles and accessibility requirements to both experiences.

Independently test both modes across Android, Windows and macOS. Evaluate Accessibility Mode through complete nonvisual walkthroughs and actual blind-user testing when available.

The official Relay website must separately demonstrate both modes through real product experiences and clearly explain their different benefits.

Never treat Accessibility Mode as a secondary feature. Digital independence is Relay's foundational mission.

| Experience | Normal Mode | Accessibility Mode |
|---|---|---|
| Primary interaction | Voice + visual UI | Voice-first, nonvisual |
| Design priority | Speed and convenience | Independence and confidence |
| Delta Engine | Visual highlights and summaries | Intelligent spoken announcements |
| Task progress | Visual timeline | Contextual spoken updates |
| Navigation | Touch, mouse, keyboard, voice | Voice and assistive navigation |
| Motion | Premium spring animations | Optional, reduced-motion support |
| Error recovery | Visual and conversational | Fully voice-guided |
| AI intelligence | Full | Full |
| Available features | All supported features | All supported features |

*Same intelligence. Different interaction philosophy. Neither mode should be an inferior version of the other.*
