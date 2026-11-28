# apps/windows

**Windows engine (C#, .NET 10).** The part of Relay that acts on Windows: hotkey, offline speech in and out (Windows) plus optional cloud speech (OpenAI-compatible Whisper/TTS, Sarvam), installed-app launching, window switching and closing, typing, verified volume, media keys, history and API-key storage. It embeds the shared Rust core (`relay_core.dll`) for parsing, policy and the voice state machine. The desktop UI (top palette, History, API setup screens) comes later and will drive this same engine.

- Owning phase: 1d onward (engine landed early at the owner's request)
- Status: engine works end to end on the dev machine via the `relay` CLI (see `docs/PROGRESS.md`). No desktop UI or installer yet.

## Build and run

Requires the .NET 10 SDK and Rust (cargo builds `relay_core.dll` automatically).

```
dotnet build apps/windows/Relay.Windows.slnx
dotnet test  apps/windows/Relay.Windows.slnx
apps/windows/src/Relay.Cli/bin/Debug/net10.0-windows/win-x64/relay.exe doctor
```

| Command | Does |
|---|---|
| `relay listen` | Ctrl + Alt + Space turns always-on listening on (rising earcon); the same keys turn it off (falling earcon) |
| `relay say "open notepad and type hello"` | runs a command from text; `--quiet` skips speech |
| `relay plan "<words>"` | shows how the core understands a command without running it |
| `relay history [n]` | what Relay did, newest first, with observed outcomes |
| `relay apps [filter]` | installed apps Relay may open |
| `relay key set|status|remove <provider>` | API keys in Windows Credential Manager (input hidden, shown masked) |
| `relay ai status / test <provider> / use <provider> <model>` | reasoning provider (cloud only, ADR-0009): OpenAI, Anthropic, Gemini, Groq, OpenRouter, DeepSeek, Cerebras, Sarvam, custom gateway |
| `relay speech status / use stt|tts <provider> [--model] [--voice] [--lang] [--url]` | speech to text and voice: `windows` (default, offline), `openai`, `sarvam`, `custom` |
| `relay speech test stt|tts` | real round trip with the chosen speech provider (STT test goes through the Windows recognizer, as live listening does) |
| `relay doctor` | checks core, speech, voices, apps, hotkey, audio, history |

## What it does today

| You say | What happens | How it is verified |
|---|---|---|
| "open notepad", "open spotfy" | launches the closest installed app (from the Start menu list only); asks "did you mean…?" on weak matches | its window appears or comes to the front |
| "open yt and go to shorts", "search youtube for lo-fi" | opens the page in the default browser | browser title shows the site; otherwise reported as unverified |
| "switch to chrome" | brings the window to the front; opens the app if it isn't running | foreground window read back |
| "close notepad", "close this" | asks first, then closes the way the close button would | window gone, or "asking about unsaved changes" |
| "type hello" | types into the window from the previous step or the front window; never presses Enter; refuses if the window changed | sent; contents not read back yet (unverified) |
| "volume up/down", "mute" | Windows audio API | level / mute read back |
| "next song", "pause" | media keys | unverified (players don't report state) |
| "what time is it", "what's the date" | spoken from the local clock | — |
| questions | says no reasoning provider is set yet | — |
| "stop listening" | turns always-on off | — |

Everything is logged to `%LOCALAPPDATA%\Relay\relay.db`. Nothing needs the internet except the web pages you ask for.
