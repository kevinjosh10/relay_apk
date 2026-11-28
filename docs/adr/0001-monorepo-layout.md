# ADR-0001: Monorepo layout

- Status: accepted
- Date: 2026-11-28

## Context

Relay spans three native apps, a shared deterministic core, provider integrations, local inference, an optional backend and a design system. The directive (§4, §39) asks for a modular monorepo with justified boundaries.

## Decision

One repository with the §39 layout, adapted where a boundary is justified:

- `core/` is a **single Rust cargo workspace** (`relay-core`) whose crates map to the §39 core areas (intent, delta, execution-policy, memory, workflows, device-mesh, synchronization) plus an `ffi` crate exposing the C ABI. One workspace means one lockfile, one toolchain pin and shared CI.
- `shared/contracts` holds the JSON Schemas every language conforms to.
- `apps/<platform>` holds each native app; `platform/<platform>` holds adapter specifications and native glue shared by more than one app target on that OS (e.g. an Android library reused by tests or a companion module).
- Directories exist only with a README stating purpose, owning phase and status — no silent placeholders.

## Consequences

- Cross-cutting changes (a contract change touching core and three apps) land atomically.
- CI must path-filter so an Android-only change does not run macOS jobs.
- Large binaries (models, release artifacts) never enter the repository; they are fetched by checksum-verified manifests.
