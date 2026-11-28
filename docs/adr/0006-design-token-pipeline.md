# ADR-0006: Design-token pipeline

- Status: accepted
- Date: 2026-11-28

## Context

Three native UI stacks (Compose, WinUI 3, SwiftUI) must share one recognisable identity. The owner requires black/white/grey only, and the accessibility spec requires measured contrast.

## Decision

- One source file, `design/tokens/tokens.json`, holding colour **roles** per theme, type scale, spacing, radii, sizes, strokes and motion.
- One generator, `scripts/design/generate_tokens.py` (Python standard library only), that **validates before generating**:
  - every colour is a neutral grey (R = G = B);
  - every contrast rule listed in the token file holds in every theme.
- Generated outputs are committed (`design/tokens/generated/`) so app builds need no Python; CI runs the generator with `--check` and fails on drift.
- Windows contrast themes map roles to the user's system colours rather than Relay's palette.

## Alternatives

Style Dictionary (Node) is the common industry tool; rejected for now because the needs are small, the validation rules are Relay-specific, and a stdlib script adds no dependency to any platform build.

## Consequences

- Adding a role means adding it to every theme (the generator rejects mismatched role sets) and, for Windows, to the high-contrast mapping.
- Swift and XAML outputs are only proven by compiling them in their apps (Phase 1d CI).
