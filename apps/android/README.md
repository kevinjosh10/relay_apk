# apps/android

**Android app.** Kotlin + Jetpack Compose. Same engine design as Windows: relay-core (Rust, via a C JNI shim) parses and authorizes; the app listens, speaks, acts, verifies and keeps History.

- Owning phase: 1c onwards
- Status (2026-11-29): **code complete, compiles offline, lint clean, 20 JVM unit tests pass. Not yet installed on a phone or emulator** (owner asked for no runs until testing). Native core build needs the Rust Android targets (below).

## What it does

| | |
|---|---|
| Turn on/off | press **volume up + volume down together** (needs Relay in Accessibility), or the button on Relay's screen. A tick when it turns on, a double tick when off. A lone volume press still changes the volume. |
| While on | foreground service with a "Relay is listening" notification and a Stop button; **edge light** around the screen in the owner's colours, brightening with your real voice level |
| Working | a notch-like **pop** drops from the top: "Step 2 of 3" with honest progress, then each result with ✓ / ✕ / ! and a colour, and it rises away |
| Speech to text | this phone's recognizer (on-device on Android 12+ where available) · OpenAI / Whisper · Sarvam (Saaras) · custom gateway |
| Voice | this phone's TTS · OpenAI · Sarvam (Bulbul) · custom; falls back to the phone's voice if the cloud voice fails |
| Questions / any request | cloud reasoning only (ADR-0009): OpenAI, Anthropic, Gemini, Groq, OpenRouter, DeepSeek, Cerebras, Sarvam, custom. The model proposes typed actions; relay-core validates and authorizes them. |
| Actions | open/switch to apps, go home ("close"), go back, open https pages, search sites, type into the focused field (never password fields), volume up/down/mute with read-back, play/pause/next/previous, time, date |
| Verified | foreground app after opening; field text after typing; stream volume after changing it; music state after play/pause. Unverifiable steps are reported as "not confirmed" |
| Keys | Android Keystore AES-GCM; never logged, backed up or shown in full |
| Screens | History (default) and API setup; setup checklist for microphone, notifications and Accessibility |

## Build

```powershell
cd apps\android
.\gradlew --offline :app:assembleDebug -Prelay.skipNative=true   # Kotlin app only (core reported missing at runtime)
rustup target add aarch64-linux-android x86_64-linux-android      # once, then:
.\gradlew :app:assembleDebug                                      # full build incl. relay-core + JNI shim
.\gradlew --offline :app:testDebugUnitTest -Prelay.skipNative=true
```

Gradle 8.14.3 runs on JDK 17 (`gradle/gradle-daemon-jvm.properties`); the toolchain versions are the ones cached on the dev machine (AGP 8.13.0, Kotlin 2.1.20, Compose BOM 2025.08.00) so the build works offline.

## Layout

`core/` relay-core bridge and models · `assistant/` the conversation loop · `exec/` actions + verification · `speech/` recognizer, mic endpointer, cloud speech, voice · `providers/` reasoning + model planner · `service/` accessibility service (chord, overlays, typing), foreground service, edge light, pop · `ui/` Compose screens · `data/` history, settings, Keystore secrets · `src/main/cpp` JNI shim.
