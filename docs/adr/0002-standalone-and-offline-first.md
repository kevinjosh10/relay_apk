# ADR-0002: Standalone-first and offline-first

- Status: accepted
- Date: 2026-11-28

## Context

Addenda A and B of the directive require every installation to be complete on its own and fully useful without internet, accounts, API keys or other devices.

## Decision

1. Each platform app embeds `relay-core` in-process and its own native adapters, storage, provider configuration and offline voice. No feature's *local* form may depend on another device, the backend or an account.
2. Mesh, sync, remote inference, community and accounts are **additive** modules, off by default.
3. Each app bundles a bootstrap runtime that works before any model download: platform-native offline TTS/STT where verified, deterministic local commands, the Delta engine and policy. Larger local models arrive through an accessible model manager with explicit consent.
4. **Local-only mode** is enforced in the provider router: when on, cloud providers are unreachable by construction, not merely hidden.
5. Cloud-to-local fallback is automatic; local-to-cloud fallback happens only to providers the user approved for that data class.
6. Every phase from Phase 1 is validated (a) standalone and (b) with networking disabled and no keys.

## Consequences

- Each app is larger (bundled runtime); acceptable for an accessibility product that must not fail offline.
- Features that inherently need connectivity (cloud providers, web retrieval, community) are labelled as such in the UI and in `FEATURE_MATRIX.md`.
