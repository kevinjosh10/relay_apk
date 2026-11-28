# ADR-0004: JSON Schema as the contract language

- Status: accepted
- Date: 2026-11-28

## Context

The directive allows versioned JSON Schema or Protocol Buffers. Contracts flow across the C ABI (ADR-0003), between devices, to the optional backend and into stored workflows that users and reviewers must be able to inspect.

## Decision

JSON Schema draft 2020-12 under `shared/contracts/relay.v1/`, one file per contract, with valid and invalid fixtures. Rust types use `serde`; platform types are generated or hand-written and must pass the shared fixtures.

## Why not Protocol Buffers (now)

- Human-inspectable payloads matter for workflow review, explainable action history and debugging accessibility issues.
- The C ABI already exchanges JSON; one encoding end to end avoids a second schema language.
- Protobuf remains an option for high-volume binary streams (audio, mesh frames) where a later ADR can justify it.

## Consequences

- Validation cost is paid at trust boundaries (FFI entry, mesh receive, backend ingress), not on every internal call.
- Schema evolution rules live in `docs/API_CONTRACTS.md`.
