# API contracts

Cross-language types are defined once as **JSON Schema (draft 2020-12)** under `shared/contracts/` (ADR-0004). Platform code, `relay-core` and the backend conform to them; fixtures prove it.

Status: **Phase 0 — policy defined; schemas land in Phase 1b.**

## Versioning

- Package version `relay.v1`. Every message carries `"schema": "relay.v1/<Name>"`.
- Within a major version, changes are **additive only**: new optional fields, new enum values that consumers must tolerate. Consumers ignore unknown fields.
- Removing or re-typing a field, or making it required, is a new major version (`relay.v2`) with an overlap period where both are accepted.
- Enumerations that drive safety decisions (risk class, outcome status, autonomy level) are closed: unknown values are treated as the *most restrictive* option.

## Core contracts (19)

| Contract | Purpose |
|---|---|
| `DeviceIdentity` | stable device ID, platform, app version, public key fingerprint |
| `DeviceCapability` | what a device can observe, execute and host |
| `ProviderConfiguration` | one configured provider for one capability (no secrets — key handle only) |
| `ModelCapability` | modalities, languages, context size, streaming, tool use of a model |
| `VoiceSession` | session ID, state machine state, language, timestamps |
| `TranscriptEvent` | partial/final text, confidence, language, source provider |
| `ScreenSnapshot` | versioned semantic view of a screen/window |
| `SemanticElement` | one element: role, label, value, state, bounds, actions, hierarchy |
| `DeltaEvent` | one meaningful change with rank and evidence |
| `TaskIntent` | objective, constraints, entities, missing info, risk, budget, state |
| `ActionProposal` | one proposed action bound to an observation version |
| `AuthorizationGrant` | scoped, expiring permission for an action |
| `ExecutionResult` | outcome status (completed, partial, failed, blocked, pending, cancelled, unknown) |
| `VerificationEvidence` | what was observed to confirm an outcome |
| `MemoryRecord` | one memory with scope, provenance, retention |
| `WorkflowDefinition` | versioned declarative workflow (no executable code) |
| `RecoveryCheckpoint` | resumable safe point for a task |
| `SynchronizationEvent` | versioned change record for sync/mesh |
| `ProviderError` | normalized provider failure with retryability |

## Secrets

No contract contains a secret. Provider keys are referenced by an opaque **key handle** resolved only inside platform secure storage.
