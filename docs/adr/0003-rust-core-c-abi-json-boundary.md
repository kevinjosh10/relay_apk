# ADR-0003: Rust core behind a C ABI with JSON messages

- Status: accepted (binding ergonomics revisited in Phase 2)
- Date: 2026-11-28

## Context

Deterministic logic — voice session state machine, Delta diffing and ranking, authorization policy, intent bookkeeping, workflow validation, sync conflict resolution — must behave identically on Android, Windows and macOS. The directive asks for Rust where justified and for JNI (Android), a documented C ABI with P/Invoke (Windows) and Swift-compatible bindings (macOS), without assuming unsupported binding generators exist.

## Options

1. **Re-implement per platform** in Kotlin, C# and Swift — three divergent copies of safety-critical logic. Rejected.
2. **UniFFI-generated bindings** — official Kotlin (JNA-based) and Swift support; no official C# generator (third-party only). Would leave Windows on a different mechanism anyway.
3. **Hand-written C ABI exchanging versioned JSON messages** — one tiny surface: `relay_core_abi_version()`, `relay_core_call(request) -> response`, `relay_core_free(ptr)`. Android reaches it through a thin JNI shim, Windows through P/Invoke, macOS through a C module map. Payloads are the `relay.v1` contracts.

## Decision

Option 3 for the stable boundary. The ABI is documented in `core/ffi/README.md` and versioned; message payloads are validated against `shared/contracts`.

## Consequences

- Serialization cost per call (micro- to low-millisecond for screen snapshots) — acceptable against the 300 ms Delta budget; measured in Phase 5 benchmarks.
- Panics never cross the FFI boundary (caught and converted to `ProviderError`-style error responses).
- Memory ownership is explicit: buffers returned by the core are freed only with `relay_core_free`.
- UniFFI may later wrap the same core for Kotlin/Swift ergonomics without changing the C ABI.
