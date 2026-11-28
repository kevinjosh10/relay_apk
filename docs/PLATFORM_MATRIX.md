# Platform capability matrix

Which operating-system mechanism backs each Relay capability, and the restrictions that bound it. Every row is **design-level and unverified on hardware** until `PROGRESS.md` records otherwise. Where a platform has no supported mechanism, Relay says so instead of approximating with a hack.

## Observation and perception

| Capability | Android | Windows | macOS |
|---|---|---|---|
| Semantic screen tree | `AccessibilityService` + `AccessibilityNodeInfo`, event-driven | UI Automation (COM `IUIAutomation`), event handlers | `AXUIElement` + `AXObserver` notifications |
| Screen pixels (permitted) | `AccessibilityService.takeScreenshot` (API 30+) or `MediaProjection` with per-session consent | `Windows.Graphics.Capture` (picker or programmatic with consent) | ScreenCaptureKit (Screen Recording permission) |
| Local OCR | ML Kit Text Recognition v2 (Latin, Devanagari, others — verify per script) | `Windows.Media.Ocr` (depends on installed language packs) | Vision `VNRecognizeTextRequest` (verify Indic support per OS version) |
| Camera | CameraX | Media Foundation / `Windows.Media.Capture` (webcam if present) | AVFoundation (Camera permission) |
| Notifications from other apps | `NotificationListenerService` (user grant) | `UserNotificationListener` — requires package identity (MSIX) + user grant | **No supported public API.** Relay can only use its own notifications and visible banners via accessibility |
| Protected content | `FLAG_SECURE` windows are not capturable — Relay reports this, never works around it | UAC secure desktop and higher-integrity windows are not observable (UIPI) | Secure text input and protected authentication sheets are not observable |

## Voice

| Capability | Android | Windows | macOS |
|---|---|---|---|
| Microphone | `AudioRecord` in a foreground service of type `microphone`; while-in-use restrictions apply | WASAPI via NAudio | `AVAudioEngine` (Microphone permission) |
| Echo cancellation / noise suppression | `AcousticEchoCanceler`, `NoiseSuppressor` (device-dependent) | Communications-mode capture effects (device-dependent) | Voice processing I/O (`setVoiceProcessingEnabled`) |
| Offline STT fallback | `SpeechRecognizer.createOnDeviceSpeechRecognizer` (API 31+, language-pack dependent) — must be verified offline | `Windows.Media.SpeechRecognition` (limited languages) — verify offline | `SFSpeechRecognizer` with `requiresOnDeviceRecognition` — verify per language |
| Offline TTS fallback | `TextToSpeech` with installed offline voices | `Windows.Media.SpeechSynthesis` / SAPI voices | `AVSpeechSynthesizer` |
| Bundled offline STT/TTS | Sherpa-ONNX / whisper.cpp via NDK | Sherpa-ONNX / whisper.cpp native DLLs | Sherpa-ONNX / whisper.cpp (Metal where supported) |
| Activation | in-app control, Quick Settings tile, accessibility shortcut, headset media button, optional assistant role | global hotkey (`RegisterHotKey`), tray icon, overlay | global hotkey, menu bar item, floating panel |
| Wake word | optional; only while a foreground service is visibly running | optional, user-session app | optional, menu bar app |

## Action and execution

| Capability | Android | Windows | macOS |
|---|---|---|---|
| Semantic actions | `AccessibilityNodeInfo.performAction` | UIA patterns: Invoke, Value, Selection, ExpandCollapse, Scroll, Toggle | `AXUIElementPerformAction`, settable attributes |
| Input simulation (last resort) | `dispatchGesture` | `SendInput` with foreground-window validation | `CGEvent` posting (Accessibility permission) |
| App launch | `PackageManager` launch intents | `ShellExecute` / AppX activation | `NSWorkspace` |
| Files | Storage Access Framework, MediaStore | `System.IO` + Shell APIs, Recycle Bin via `SHFileOperation`/`IFileOperation` | `FileManager`, `trashItem(at:)` |
| Hard limits | Play policy: autonomous AccessibilityService use must qualify as an accessibility tool (`isAccessibilityTool`) and pass review | never bypass UAC, secure desktop, Windows Hello, integrity levels; no admin rights for normal use | never bypass TCC, Gatekeeper, SIP; Automation (Apple Events) needs per-app consent |

## Security and identity

| Capability | Android | Windows | macOS |
|---|---|---|---|
| Secret storage | Android Keystore (hardware-backed where available) wrapping AES-GCM keys | Credential Manager (`PasswordVault`) + DPAPI | Keychain Services |
| User verification | `BiometricPrompt` | Windows Hello (`UserConsentVerifier`) | LocalAuthentication (Touch ID / password) |
| Password managers | Credential Manager, Autofill Framework | Credential Manager | Keychain / AutoFill |

## Runtime and distribution

| Capability | Android | Windows | macOS |
|---|---|---|---|
| Background presence | foreground service with visible notification | tray app in the user session; optional start at login | menu bar app (`LSUIElement`); login item via `SMAppService` |
| Packaging | APK, AAB; release signing | self-contained EXE; MSIX and/or installer; Start menu + uninstall | APP + DMG; Developer ID, hardened runtime, notarization |
| Architectures | arm64-v8a, x86_64 (emulator), armeabi-v7a if justified | x64 first, ARM64 when native deps build and test | Apple Silicon first, Intel if tested |
