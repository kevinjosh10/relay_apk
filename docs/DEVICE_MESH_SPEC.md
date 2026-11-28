# Relay Device Mesh — draft specification

Status: **draft (Phase 0).** Implementation is Phase 7. The mesh is optional: every device is complete without it (ADR-0002).

## Goals

- Pair Android, Windows and macOS installations of one user, with accessible verification.
- Authenticated, encrypted communication on the local network; optional relay-assisted connectivity across networks.
- Read-only assistance, task handoff and remote execution as **separate** permissions.
- Each receiving device remains the sole authority over actions on itself.

## Identity

- Each installation generates a long-term device key pair on first run, stored in platform secure storage; the public key's fingerprint is the device ID.
- Keys never leave the device. Revocation is per device and propagates to the other paired devices.

## Pairing (candidate design)

1. Device A shows a QR code (device ID, ephemeral key, LAN endpoint) and speaks/shows a short pairing code.
2. Device B scans the QR or the user enters the code; both derive a short authentication string from the handshake transcript.
3. Both devices **speak and display** the same short code; the user confirms on both. This defeats a man in the middle without requiring sight.
4. Each side records the peer's public key, capabilities and granted scopes.

## Transport (decision in Phase 7 ADR)

Candidates, both using maintained implementations — no custom cryptography:

- **Noise protocol** (e.g. `XX` pattern) over TCP/QUIC, via a maintained library.
- **Mutually authenticated TLS 1.3** with pinned device certificates.

Discovery via mDNS/DNS-SD where the platform allows; manual address entry as fallback. Optional relay service forwards only encrypted frames and has no execution authority.

## Messages

Mesh messages are the `relay.v1` contracts (`SynchronizationEvent`, `TaskIntent` handoffs, `ActionProposal` requests, `ExecutionResult` replies) inside authenticated, encrypted frames carrying sender ID, monotonically increasing counters, message IDs and expiry. Receivers reject replays, unknown senders, expired messages and out-of-scope requests.

## User-visible guarantees

- A visible and spoken indicator whenever another device observes or controls this one.
- Local emergency stop always works, with or without the network.
- No hidden remote access, no covert monitoring.
