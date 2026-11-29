# Known limitations

Honest constraints on what Relay can do, and why. Kept current as phases land.

## Platform policy and OS boundaries (permanent)

- **Android — Play policy.** Autonomous use of `AccessibilityService` must qualify as an accessibility tool and pass Google Play review. Universal Mode on Android must use supported integrations; it cannot assume blanket accessibility-service automation.
- **Android — protected windows.** Apps marking windows `FLAG_SECURE` (banking, payments, some media) cannot be captured. Relay reports that it cannot see them; it never works around it.
- **Android — microphone.** Background capture needs a visible foreground service; always-on wake word is constrained by OS power and privacy rules.
- **Windows — integrity boundaries.** UAC prompts, the secure desktop and higher-integrity windows are not observable or automatable by a normal-privilege app. Relay hands control to the user there.
- **Windows — notifications.** Reading other apps' notifications requires package identity (MSIX) and user permission.
- **macOS — notifications.** There is no supported public API to read other apps' notifications. Notification Intelligence on macOS is limited to what is visible via accessibility.
- **macOS — permissions.** Accessibility, Screen Recording, Microphone and Automation are granted by the user in System Settings; Relay can guide but not grant them.
- **All platforms.** Relay never bypasses CAPTCHAs, authentication challenges or anti-bot protections, and never captures OTPs, UPI/banking PINs or device-unlock secrets. Payments always end in the official app's own authentication.

## Current engineering state (changes as work lands)

- **Screen agent (ADR-0010).** Quality depends on the reasoning model: free routers (FreeLLMAPI "auto") sometimes miscount list items, claim success early (Relay's checks catch the common cases: unsent drafts, switches still in the old state) or time out. It works only as well as each app exposes its accessibility tree; some apps hide controls (Google Messages hides its text box until focused — Relay drafts with the SMS intent instead).
- Screen contents (never password text) go to the chosen reasoning provider only after the user's one-time consent; revoke it in settings.
- Windows: the screen agent is unit-tested but has not been run live on this PC (it would take over mouse and keyboard). SMS isn't possible on Windows; email drafts open the default mail app.
- **Android (2026-11-29): code complete, not yet run.** It compiles, lints and passes 20 JVM unit tests, but has not been installed on a phone or emulator. The native core needs `rustup target add aarch64-linux-android x86_64-linux-android` once before a full build.
- Android: the volume-up + volume-down shortcut, the edge light, the task pop, typing and "it worked" checks all need Relay turned on in Accessibility settings. Without it Relay still listens from its own screen, but says it can't confirm actions.
- Android: accessibility services don't receive volume keys while the screen is off, so the shortcut works only with the screen on. Holding both volume keys for 3 seconds is also Android's own accessibility shortcut; Relay reacts to a quick press of both.
- Android 12+ may refuse to start microphone listening from the background (when the shortcut is pressed in another app). Relay then says so and asks you to open it once; it never listens hidden. Not yet checked on a device.
- Android speech: on Android 12+ the on-device recognizer is used when the phone has one; on older phones the system recognizer is asked to prefer offline but may use its own network service. Cloud transcripts on Android have no second recognizer to agree with, so actions that change something are read back first.
- Android "close app" goes to the home screen (apps can't close other apps); "close the window" goes back one screen.
- Reasoning is cloud-only by owner decision (ADR-0009): offline, Relay runs commands from its local parser and catalog but cannot answer open-ended questions.
- Cloud speech (OpenAI-compatible, Sarvam) is sent per utterance, after the Windows recognizer finds where speech starts and ends. If Windows hears nothing, nothing is sent; very quiet or very short speech (< 400 ms) is not transcribed.
- A cloud transcript has no confidence score. It is trusted only when the Windows recognizer heard the same words; otherwise Relay reads the request back ("I heard … Is that right?") before any step that changes something. Expect more read-backs for accents or languages SAPI en-US handles poorly.
- Cloud voice adds the provider's synthesis time before Relay speaks (about 3.7 s through the owner's gateway); there is no streaming playback yet.
- Sarvam speech and chat are written to the official API reference but not yet run with a real Sarvam key. OpenAI paths were run through the owner's OpenAI-compatible gateway, not api.openai.com directly.
- Windows app cannot be built locally until the .NET SDK is installed; macOS app cannot be built locally at all (CI only).
- macOS distribution builds need the owner's Apple Developer ID for signing and notarization; Windows release signing needs a code-signing certificate.
- No licence has been chosen for the repository; until the owner chooses one, all rights are reserved.
