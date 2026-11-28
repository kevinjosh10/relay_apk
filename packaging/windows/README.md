# packaging/windows

**Windows installer.** `build-installer.ps1` produces `out/RelaySetup-<version>-win-x64.exe`: one self-contained file with the Relay desktop app inside (source: `apps/windows/src/Relay.Setup`).

- Owning phase: 14 (packaging); installer written 2026-11-29
- Status: **code complete, compiles, logic unit-tested (6 tests on temp folders); the publish script and a real install have not been run yet** (owner asked for no runs on the dev laptop until testing; the first publish downloads the .NET runtime packs).

## What the installer does

| | |
|---|---|
| Where | `%LOCALAPPDATA%\Programs\Relay\app` — per user, **no administrator rights, no UAC prompt** |
| Start menu | `Relay` shortcut |
| Start at sign-in | optional checkbox (on by default) → `HKCU\...\Run\Relay = "Relay.exe" --background` (tray + notch, no window) |
| Apps & features | registered under `HKCU\...\Uninstall\Relay` with uninstall and quiet-uninstall commands |
| Updates | running the newer installer swaps the app folder in place; a damaged installer leaves the working version untouched |
| Uninstall | keeps history, settings and API keys unless "Also delete…" is ticked (then removes `%LOCALAPPDATA%\Relay` and every `Relay/provider/*` entry in Credential Manager) |
| Silent | `RelaySetup.exe --quiet [--no-autostart]`, `RelaySetup.exe --uninstall --quiet [--delete-data]`; exit code 0 ok, 1 failed, 2 nothing inside |
| Accessibility | one window, keyboard-first (Enter = primary, Esc = cancel), status changes announced as an assertive live region |

## Build

```powershell
powershell -ExecutionPolicy Bypass -File packaging\windows\build-installer.ps1
```

## Not yet done

- Code signing (needs a certificate from the owner); until then SmartScreen warns on first run.
- The `relay` command-line tool is not installed (the desktop app is `Relay.exe`; on Windows the CLI's `relay.exe` would clash in the same folder).
