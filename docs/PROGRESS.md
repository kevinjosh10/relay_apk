# Progress log

Append-only. Each entry states what was done, the evidence, and what is still unverified. Claims without evidence do not go here.

---

## 2026-11-28 — Phase 0: research and environment validation

**Done**

- Inspected the remote repository: one commit (`3a96891 Initial commit`, one-line README). Building on top of it.
- Inspected the supplied branding: one monochrome raster logo. Findings in `DESIGN_SYSTEM.md`. No fonts or colour references supplied.
- Inspected the dev machine and toolchains by direct commands — results in `ENVIRONMENT.md`.
- Wrote the engineering context set required by `PRODUCT_SPEC.md` §40 and ADRs 0001–0004.
- Created the monorepo skeleton; every module directory carries a README with purpose, phase and status.

**Evidence**

- Tool versions and SDK inventories: `ENVIRONMENT.md` (captured from command output, not assumed).
- Remote state: `git ls-remote` and `git log` output at clone time.

**Unverified / blocked**

- Push authentication — confirmed by the Phase 0 push itself.
- Windows builds: no .NET SDK installed (needs owner approval to install).
- macOS builds: no Mac; CI runner planned in Phase 1d.
- No provider API keys yet; no physical test devices enumerated yet.

**Feature status change:** none (all features `—`).

---

## 2026-11-28 — Phase 1a: design system

**Done**

- Owner direction captured as `PRODUCT_SPEC.md` Addendum C after iterating live with the owner (several choices superseded: X palette, Geist, Instrument Serif, slab wordmark).
- Tokens v4 (`design/tokens/tokens.json`): neutral charcoal dark theme + high-contrast mode, fade ramp, type scale, X pill shapes, spring motion, desktop palette and phone edge-light specs.
- Generator `scripts/design/generate_tokens.py` (stdlib): validates neutrality, role parity and 26 WCAG contrast pairs; emits Kotlin, WinUI XAML (+ high-contrast dictionary), Swift, CSS and a contrast report; `--check` detects drift.
- Logo pipeline `scripts/brand/build_logo_assets.py`: transparent marks, app-icon master, vector trace verified at IoU 0.994 (refuses to run if the master's hash changes).
- Wordmark `scripts/brand/build_wordmark.py`: lowercase "relay" from Lexend 700 outlines.
- Fonts: General Sans (ITF FFL — fetched, not committed, per its licence), DM Mono and Lexend (OFL, committed). Licence texts read in full.
- `design/preview/index.html`: History + API setup in their honest first-run state.
- ADR-0005 (typography and wordmark), ADR-0006 (token pipeline), ADR-0007 (activation and presence).

**Evidence**

- `generate_tokens.py`: "tokens v4.0.0: 26 contrast checks passed"; `--check`: "outputs up to date". Negative tests: a tinted grey (#536471) and a 4.30:1 pair were both rejected.
- `build_logo_assets.py`: IoU 0.99388 ≥ 0.985 gate; coarser trace (step 128) correctly failed the gate.
- fonttools: names, versions, OFL/FFL licence strings, axes, glyph coverage; Windows Nirmala UI covers all nine priority Indic scripts (glyph level).
- Preview checked in the browser: fonts reported `loaded`; tab and high-contrast states read back from computed styles. Found and fixed: selected tab invisible in high contrast (added an outline ring).

**Unverified**

- Kotlin output compiles only in Phase 1c; XAML and Swift outputs only in Phase 1d CI.
- Indic shaping quality on each platform; macOS font fallback.
- macOS default activation shortcut not chosen (Ctrl+Option+Space collides with VoiceOver).
