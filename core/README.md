# core

**relay-core (Rust workspace).** Shared deterministic core compiled into every platform app (ADR-0003). Pure logic: no audio, screens, keychains or network.

- Owning phase: 1b
- Status: `intent`, `execution-policy`, `voice`, `ffi` implemented and tested on Windows x64 (46 tests, clippy `-D warnings` clean). `delta`, `memory`, `workflows`, `device-mesh`, `synchronization` not started.

| Crate | Does |
|---|---|
| `intent` (`relay-intent`) | Offline parsing of finalized utterances into ordered actions ("open yt and go to shorts" → open YouTube, open youtube.com/shorts); typo-tolerant name matching; unresolved clauses reported, never guessed |
| `execution-policy` (`relay-policy`) | Allow / confirm / deny per action from risk class, autonomy level and transcript finality |
| `voice` (`relay-voice`) | 15-state voice session machine; interrupt from any active state; always-on loop |
| `ffi` (`relay-ffi` → `relay_core.dll/.so/.dylib`) | C ABI: `relay_core_abi_version`, `relay_core_call(json) -> json`, `relay_core_free` |

```
cargo test --workspace
cargo clippy --workspace --all-targets -- -D warnings
cargo build -p relay-ffi --release      # target/release/relay_core.dll
```

## FFI requests (ABI 1)

| `op` | Fields | Result |
|---|---|---|
| `version` | — | `{abi, crate}` |
| `plan` | `utterance`, `final`, `autonomy` (`guide`/`assist`/`delegate`) | steps with `action`, `describe`, `risk`, `decision`; `unresolved`; `needs_confirmation` |
| `resolve_name` | `spoken`, `candidates`, `limit` | ranked `{candidate, score}` |
| `voice_step` | `session {state, always_on}`, `event` | next session, or `invalid_transition` error |
