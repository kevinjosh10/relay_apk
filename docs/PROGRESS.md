# Progress log

Append-only. Each entry states what was done, the evidence, and what is still unverified. Claims without evidence do not go here.

---

## 2026-11-28 — Phase 0: research and environment validation

**Done**

- Inspected the remote repository: one commit (`3a96891 Initial commit`, one-line README). Building on top of it.
- Inspected the supplied branding: one monochrome raster logo. Findings in `DESIGN_SYSTEM.md`. No fonts or colour references supplied.
- Inspected the dev machine and toolchains by direct commands — results in `ENVIRONMENT.md`.
- Wrote the engineering context set required by `PRODUCT_SPEC.md` §40 and ADRs 0001–0004.
- Created the monorepo skeleton; every module directory carries a README with purpose, phase and status.

**Evidence**

- Tool versions and SDK inventories: `ENVIRONMENT.md` (captured from command output, not assumed).
- Remote state: `git ls-remote` and `git log` output at clone time.

**Unverified / blocked**

- Push authentication — confirmed by the Phase 0 push itself.
- Windows builds: no .NET SDK installed (needs owner approval to install).
- macOS builds: no Mac; CI runner planned in Phase 1d.
- No provider API keys yet; no physical test devices enumerated yet.

**Feature status change:** none (all features `—`).

---

## 2026-11-28 — Phase 1a: design system

**Done**

- Owner direction captured as `PRODUCT_SPEC.md` Addendum C after iterating live with the owner (several choices superseded: X palette, Geist, Instrument Serif, slab wordmark).
- Tokens v4 (`design/tokens/tokens.json`): neutral charcoal dark theme + high-contrast mode, fade ramp, type scale, X pill shapes, spring motion, desktop palette and phone edge-light specs.
- Generator `scripts/design/generate_tokens.py` (stdlib): validates neutrality, role parity and 26 WCAG contrast pairs; emits Kotlin, WinUI XAML (+ high-contrast dictionary), Swift, CSS and a contrast report; `--check` detects drift.
- Logo pipeline `scripts/brand/build_logo_assets.py`: transparent marks, app-icon master, vector trace verified at IoU 0.994 (refuses to run if the master's hash changes).
- Wordmark `scripts/brand/build_wordmark.py`: lowercase "relay" from Lexend 700 outlines.
- Fonts: General Sans (ITF FFL — fetched, not committed, per its licence), DM Mono and Lexend (OFL, committed). Licence texts read in full.
- `design/preview/index.html`: History + API setup in their honest first-run state.
- ADR-0005 (typography and wordmark), ADR-0006 (token pipeline), ADR-0007 (activation and presence).

**Evidence**

- `generate_tokens.py`: "tokens v4.0.0: 26 contrast checks passed"; `--check`: "outputs up to date". Negative tests: a tinted grey (#536471) and a 4.30:1 pair were both rejected.
- `build_logo_assets.py`: IoU 0.99388 ≥ 0.985 gate; coarser trace (step 128) correctly failed the gate.
- fonttools: names, versions, OFL/FFL licence strings, axes, glyph coverage; Windows Nirmala UI covers all nine priority Indic scripts (glyph level).
- Preview checked in the browser: fonts reported `loaded`; tab and high-contrast states read back from computed styles. Found and fixed: selected tab invisible in high contrast (added an outline ring).

**Unverified**

- Kotlin output compiles only in Phase 1c; XAML and Swift outputs only in Phase 1d CI.
- Indic shaping quality on each platform; macOS font fallback.
- macOS default activation shortcut not chosen (Ctrl+Option+Space collides with VoiceOver).

---

## 2026-11-28 — Engine first (owner: "start backend, figure out front end later; don't compromise UX")

**Done**

- .NET 10 SDK 10.0.404 installed (owner approved).
- `relay-core` Rust workspace (`core/`): intent parsing, policy, 15-state voice machine (now with multi-step loops), C ABI. Hardened after an automated security review: spoken names containing paths, flags or shell syntax are refused; strict hostname check for URLs.
- Windows engine (`apps/windows`): P/Invoke to `relay_core.dll`; Ctrl+Alt+Space global hotkey on its own message loop; in-memory earcons; offline SAPI speech recognition (dictation + a command grammar built from installed app names) and synthesis; app launch only via the shell AppsFolder list; window focus/close with verification; Unicode typing guarded by a foreground re-check; volume through the Core Audio API with read-back; media keys; SQLite history; API keys in Windows Credential Manager; the conversation loop (read back low-confidence commands, confirm consequential steps, "did you mean", stop on failure, short spoken summaries).
- `relay` CLI host: `listen`, `say`, `plan`, `history`, `apps`, `key`, `doctor`.

**Evidence**

- Rust: 49 tests pass; `cargo clippy --workspace --all-targets -D warnings` clean.
- .NET: build 0 warnings / 0 errors (warnings as errors); 21 xUnit tests pass (interop round trip, policy across the boundary, history store, yes/no parsing incl. invisible characters, earcon WAV, credential-id validation).
- NuGet audit blocked `SQLitePCLRaw.lib.e_sqlite3 2.1.11` (GHSA-2m69-gcr7-jv3q, high); pinned the patched 2.1.14 with `Microsoft.Data.Sqlite 10.0.15`.
- `relay doctor` on the dev machine: all 7 checks pass (core ABI 1; recognizer en-US MS-1033-80-DESK; 5 voices; 218 installed apps; Ctrl+Alt+Space free; audio readable; history DB).
- Real runs on the dev machine: "open notepad and type Hello from Relay" → Notepad window observed (3.2 s), text sent (unverified by design); "open notpad" → Notepad (fuzzy match); "what time is it" → spoken; "fly me to the moon" → refused as not understood; "close notepad" → confirmation asked, "no" → cancelled; "volume up"/"volume down" → read back 0.32 → 0.42 → 0.32 (46 ms / 27 ms). History shows each with its observed outcome.
- Bug found and fixed in the run: piped answers from PowerShell 5.1 carry a byte-order mark, so "no" was not recognized (it failed safe — nothing was closed).

**Unverified / known gaps**

- `relay listen` with a real voice: hotkey registration verified, but no spoken session has been run yet (needs the owner at the microphone). Earcon latency is printed on each activation but not yet measured.
- Windows 11 Notepad reopens saved tabs, so "open notepad and type …" typed into the restored `README.md` tab rather than a new document. "Type after open" should target a new blank document.
- Typed text is not read back (needs UI Automation, Phase 4). Media keys cannot be verified.
- Questions need a reasoning provider (none configured). Recognition is English only (SAPI en-US); Indian languages need Whisper/Sherpa-ONNX models (download needs owner approval).
- No desktop UI, tray icon or installer yet.

---

## 2026-11-28 — Windows desktop shell: notch, workspace, tray; any-request planning

**Done**

- Owner direction: always-on-top notch with progress and task pops (laptop), edge light + task pop (phone), final wordmark font, design skills, reference study, "listen should handle anything".
- Installed and read design skills: apple-design, emil-design-eng, animate, choreograph, review-animations, high-end-visual-design, minimalist-ui, apple-hig (plus existing taste-skill, impeccable, ui-ux-pro-max, frontend-design). Studied raycast.com, wisprflow.ai, nothing.tech, linear.app, apple.com, vercel.com/geist in the browser (consent banners declined). See FRONTEND_REFERENCES.md.
- Wordmark rebuilt from Albert Sans 800 (owner-confirmed against their reference; OFL).
- Windows shell in WPF (ADR-0008): notch island (off / listening with real mic level / working with step n of total and honest progress / asking with Yes-No / finished-task cards), workspace (History, API setup, command box), tray menu, single instance, non-activating overlay.
- "Model proposes, policy disposes" for any request: unmatched requests go to the reasoning provider, which may only return Relay's typed actions; new relay-core `validate` + FFI `decide` validate every field and apply policy before execution.
- Owner-supplied test key stored only in Windows Credential Manager (`Relay/provider/custom`), pointing at the owner's local proxy.

**Evidence**

- Rust: 57 tests pass (incl. model proposals `cmd /c del…` denied, unknown action kinds rejected, file/javascript/credential URLs refused); clippy -D warnings clean.
- .NET: solution builds with 0 warnings; 21 tests pass.
- Real runs via the owner's proxy (169 models discovered): "could you pull up the calculator for me" → Calculator opened (window observed); "what's 15 percent of 2400" → "Fifteen percent of 2400 is 360"; "make it a bit quieter" / "bring the sound back up a little" → volume 0.32→0.22→0.32 read back; "send an email to my boss…" → honestly unsupported; adversarial app name → no match, nothing launched. Bug found and fixed: "find me some lofi music" searched for "me some…" (parser filler).
- Desktop app driven through UI Automation: typed commands, Yes/No on the island, listening toggled; island states self-rendered to PNG and reviewed (DESIGN_AUDIT.md round 1, six findings fixed).

**Unverified / limits**

- Spoken commands with a real microphone (needs the owner). Recognition is Windows SAPI en-US.
- The owner's proxy runs on 127.0.0.1 but likely forwards to cloud models; Relay treats loopback as local and cannot see further.
- Android app (edge light, phone pop) not started; website not started. Directive conflict pending owner answer: hardware-independence directive (no local models) vs. the later universal directive (local inference).

---

## 2026-11-28 — Colour, multi-step end to end, second security pass

- Owner: "use colours too, as in my inspirations". Tokens v5 add semantic colours (success green, danger red, warning amber, info blue; 42 contrast checks pass) and the edge-light palette. Windows shell: outcome rings/glyphs coloured, progress and listening dot in blue; colour always paired with a glyph.
- Multi-step through the desktop app via UI Automation: "open calculator, then search youtube for relaxing piano and turn the volume down a little" → 3 steps, each verified (Calculator window seen; YouTube results title seen; volume 0.32→0.22 read back); notch showed 1/3, 2/3, 3/3 with a card per step.
- Bug found and fixed: a command typed while Relay was still speaking was dropped; it is now queued and runs next. (Volume restored to 0.32 afterwards; test Calculator closed via the notch's Yes.)
- Security review (second pass) fixed: model-proposed text longer than its read-back is refused and line breaks are shown; model-proposed websites outside the known-site catalog need confirmation by real host; denylist adds .arpa/.test/.example/.invalid/.onion and wildcard-DNS services. 63 Rust tests, 21 .NET tests pass.

---

## 2026-11-28 — Cloud-only reasoning; Whisper and Sarvam keys for speech and chat; two more security passes

**Owner decision** (resolves the pending directive conflict): "Cloud only, no models. Piper and Whisper are fine, small ones, not our own downloaded LLMs. Make sure it works with Whisper and Sarvam keys." Recorded as ADR-0009 and PRODUCT_SPEC Addendum D. Features 35 and 40 dropped; Ollama removed from the provider catalog.

**Done**

- Contracts read from official docs: Sarvam `POST /speech-to-text` (multipart, `api-subscription-key`, saaras:v4, mode, language_code), `POST /text-to-speech` (JSON, `language_code`, bulbul:v3 speakers, base64 WAV in `audios`, 2,500 chars), `POST /v2/chat/completions`; OpenAI `/audio/transcriptions` and `/audio/speech` (whisper-1 deprecated, shutdown announced for 2027-02-26).
- Windows engine: `SpeechService` (OpenAI-compatible + Sarvam STT/TTS, per-utterance audio captured by the Windows recognizer as endpointer, interruptible WAV playback, Windows voice/recognizer fallback), Sarvam reasoning provider (one-token chat as its connection test), shared `EndpointPolicy` so "Allow cloud providers" gates speech and reasoning alike. CLI `relay speech …`; desktop API setup rows 01/02 now choose provider, model, voice, language and run a real test.
- Security (background reviews): known sites became an exact allowlist of catalog pages (closes `/amp/`, `btnI`, double-encoded redirector bypasses); the command queue no longer fails open (yes/no never queued, stop clears it, replay only when idle and still listening).

**Evidence**

- Rust: 63 tests pass, clippy -D warnings clean. .NET: 0 warnings, 32 tests pass (contract tests for each request/response shape, cloud-off sends nothing, key never echoed in errors, WAV duration incl. streamed placeholder sizes, recognizer hands over utterance audio, playback stops within 1 s).
- Bug found by test and fixed: `SoundPlayer.Stop()` did not interrupt `PlaySync()` (stop took 19.4 s); playback is now asynchronous with a header-derived wait.
- Live through the owner's OpenAI-compatible gateway (127.0.0.1:31415, key in Credential Manager): `relay speech test stt` → recognizer-captured recording of "Open the calculator and tell me the time." transcribed exactly (1,422 ms); `relay speech test tts` → WAV voice returned and played (3,716 ms); `relay say "what time is it"` answered with the cloud voice; voice set to Sarvam with no key → logged reason and spoke with the Windows voice. Same two tests pressed through UI Automation in the desktop app: both results shown in the window.

**Unverified / limits**

- Sarvam (speech and chat) not yet run with a real Sarvam key; api.openai.com not run directly (only via the gateway). Needs the owner's keys: `relay key set sarvam`, `relay key set openai`.
- Spoken input from a real microphone with cloud STT still needs the owner at the microphone.
- Local Whisper small / Piper not added yet (allowed by ADR-0009; model downloads need owner approval).
- Follow-up (background security review): cloud transcripts no longer bypass the mis-hearing guard. Confidence is 1 only when the Windows recognizer heard the same words (case/punctuation ignored), else 0, so consequential steps get a read-back first. 37 .NET tests pass.

---

## 2026-11-29 — Windows installer (code complete; not run)

Owner instruction: build everything end to end, run nothing on the laptop until told (compile + silent unit tests allowed). A Sarvam key was pasted in chat; it was **not** stored or used — the owner stores it with `relay key set sarvam` when testing.

- `apps/windows/src/Relay.Setup` (RelaySetup.exe): per-user install to `%LOCALAPPDATA%\Programs\Relay` with no admin rights, Start-menu shortcut, optional start at sign-in (`--background`), Apps & features entry, in-place update that keeps the working version if the payload is damaged, zip-slip-safe extraction, uninstall that keeps data unless asked (then deletes `%LOCALAPPDATA%\Relay` and `Relay/provider/*` keys), quiet mode with exit codes, self-relaunch from %TEMP% so it can delete itself.
- `packaging/windows/build-installer.ps1`: self-contained ReadyToRun publish of the desktop app → zip payload → single-file compressed installer + SHA-256.
- Evidence: solution builds with 0 warnings; 41 silent tests pass (6 installer tests on temp folders with a recording system seam; audio tests excluded by instruction).
- Unverified: publish script not run (first run downloads .NET runtime packs); no real install/uninstall performed; installer UI not opened; not code-signed.

---

## 2026-11-29 — Android app (code complete; not run on a device)

- `apps/android`: Kotlin + Compose app with the same engine design as Windows. relay-core is cross-compiled per ABI and linked through a C JNI shim (UTF-8 byte arrays, no new Rust dependencies). Assistant loop, model planner (proposals only, validated by relay-core), cloud-only reasoning incl. Sarvam, speech (phone recognizer on-device where available; OpenAI/Whisper, Sarvam, custom via an energy endpointer that sends one clip per utterance), phone TTS + cloud voices with fallback, Keystore-encrypted keys, SQLite History.
- Phone surfaces the owner asked for: volume up + down together toggles always-on listening (accessibility key filter; lone presses replayed as normal volume steps), edge light in the edge-light token colours following the real mic level, notch-like pop with "Step n of N" progress and ✓/✕/! results, haptic ticks. Verified execution: foreground app, field text read-back, stream volume, music state.
- Hardened from the Windows reviews: queue never fails open, cloud transcripts read back before changing anything, partial results never used, redirects not followed with keys, no DNS lookups in the loopback check, backups and device transfer excluded.
- Evidence: offline Gradle build (AGP 8.13.0, Kotlin 2.1.20, JDK 17 daemon) compiles with 0 Kotlin warnings; `lintDebug` 0 errors; 20 JVM unit tests pass (chord detector, endpointer, WAV, endpoint policy, planner JSON, spring, provider request/response contracts, core JSON mapping); debug APK assembles without the native core; JNI shim compiles with NDK clang `-Wall -Wextra -Werror`.
- Unverified: not installed on any phone or emulator; native core not linked (Rust Android targets not installed: `rustup target add aarch64-linux-android x86_64-linux-android`); overlays, chord, speech and actions never exercised on a device.

---

## 2026-11-29 — Full Android build with relay-core; release pipeline; custom speech key isolation

- Owner approved installing the Rust Android targets (`rustup target add aarch64-linux-android x86_64-linux-android`, done).
- Full debug APK built with relay-core: `librelay_jni.so` for arm64-v8a and x86_64 inside the APK, exporting `Java_app_relay_core_RelayCoreNative_call/abiVersion` and `relay_core_*` (llvm-nm), LOAD segments 16 KB aligned (llvm-readelf). Still not installed on a device.
- Security (background review): custom speech now uses its own key `custom-speech` on Windows and Android (with its own key field), so the custom reasoning gateway key can never be sent to a separately typed speech address. Tests added on both platforms. Windows: 42 silent tests pass; Android: 21 unit tests pass, lint 0 errors.
- Owner asked for every release in git: `.github/workflows/ci.yml` (Rust tests + clippy, Windows build + tests, Android tests + lint + APK on every push) and `.github/workflows/release.yml` (per `v*` tag: version check, Windows installer, Android APK, SHA-256 files, GitHub pre-release with notes from `docs/releases/`). Android release signing uses the owner's keystore from repository secrets when added; otherwise a clearly named debug-signed APK.
- Unverified: neither workflow had run before this push; their first runs are the evidence.
- **v0.1.0 released** by the workflow (run 46183988091, all 4 jobs green): GitHub pre-release with `RelaySetup-0.1.0-win-x64.exe` (131,765,429 bytes), `Relay-0.1.0-android-debug.apk` (13,448,070 bytes) and their `.sha256` files. First CI run on main green (Rust, Windows, Android); CI with SHA-pinned actions green (fbf814a). Still not installed on a device or a fresh PC.
- Dependabot limited to minor/patch updates of the pinned actions; its first major-version PRs (e.g. checkout v4→v7, one failing CI) are not wanted and can be closed.
