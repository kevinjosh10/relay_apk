# Design system

Status: **Phase 1a — tokens v4, fonts, wordmark and brand assets in place.** Platform themes consume them from Phase 1c (Android) and 1d (Windows, macOS).

Source of truth: `design/tokens/tokens.json` → `scripts/design/generate_tokens.py` → `design/tokens/generated/` (Kotlin, XAML ×2, Swift, CSS, contrast report). Never edit generated files. Visual reference: `design/preview/index.html` — the real app structure in its honest first-run state (serve `design/` locally; run `scripts/brand/fetch_fonts.py` first).

## Direction (owner, 2026-11-28 — `PRODUCT_SPEC.md` Addendum C)

Follow the owner's references, do not invent: an editorial list (huge numerals, items fading through greys, tiny uppercase mono labels, hairline rules), the Aeonik type specimen, and Noctra (uppercase mono, numbered rows). Dark only, neutral greys, high-contrast mode. X pill buttons and shapes. Apple-grade springs. No fake data, no feature showcase: the app opens on **History**; the only other primary surface is **API setup**.

## Brand

| Asset | Rule |
|---|---|
| Mark (two figures) | master `design/brand/logo/relay-mark-original.png`, never edited; derived formats via `scripts/brand/build_logo_assets.py` (trace IoU 0.994, pending owner review). One colour. |
| Wordmark | lowercase "relay", Lexend 700 converted to one outline path (`design/brand/wordmark/relay-wordmark.svg`, `currentColor`) by `scripts/brand/build_wordmark.py`. Never typeset live. |

## Colour (neutral greys only — enforced)

| Role | Default | High contrast | Use |
|---|---|---|---|
| `background` | `#161616` | `#000000` | canvas (neutral charcoal) |
| `surface` | `#1E1E1E` | `#000000` | selected tab, panels, sheets |
| `surfaceHover` | `#242424` | `#1A1A1A` | hover / pressed |
| `onBackground` | `#EDEDED` | `#FFFFFF` | newest / primary text |
| `textSecondary` | `#A3A3A3` | `#FFFFFF` | supporting text, labels |
| `textTertiary` | `#808080` | `#E0E0E0` | oldest fade step; on `background` only |
| `divider` | `#2E2E2E` | `#8A8A8A` | hairline rules |
| `outline` | `#6E6E6E` | `#FFFFFF` | pill borders, inputs, selected ring |
| `primary` / `onPrimary` | `#EDEDED` / `#161616` | `#FFFFFF` / `#000000` | filled / pressed pill |
| `focusRing` | `#EDEDED` | `#FFFFFF` | 2-unit ring, 2-unit offset |

The **fade ramp** `onBackground → textSecondary → textTertiary` carries hierarchy in lists (newest brightest), as in the reference. `textTertiary` is the lowest grey allowed for readable text (4.58:1). 26 checked pairs pass: `design/tokens/generated/contrast-report.md`. Every state is also shown by shape (ring, fill, ✓ ⚠ ◌), never by tone alone. Windows contrast themes use the user's system colours.

## Typography

| Style | Size / line | Weight | Face | Use |
|---|---|---|---|---|
| `numeral` | 120 / 104, −4.8 | 300 | General Sans, tabular | real counts only (e.g. actions done) |
| `display` | 44 / 48, −0.9 | 400 | General Sans | screen statement, history entries |
| `title` | 28 / 32, −0.3 | 500 | General Sans | row names |
| `headline` | 20 / 24 | 500 | General Sans | section heads |
| `body` / `bodyStrong` | 15 / 22 | 400 / 600 | General Sans | text |
| `button` | 15 / 20 | 500 | General Sans | pills, tabs |
| `amount` | 15 / 22 | 500 | General Sans, tabular | money, quantities |
| `label` | 12 / 16, +0.5, UPPERCASE | 400 | DM Mono | `NO — 01`, field labels, facts |
| `caption` | 13 / 18, +0.3, UPPERCASE | 400 | DM Mono | status lines |

Uppercase is display-only; screen readers get the real case. Indic scripts fall back to OS fonts (Windows Nirmala UI verified for all nine). Font licences: ADR-0005.

## Shape and motion

Pills for buttons and tabs (X); 4 for inputs; 16 for dialogs; 24 for sheets and the desktop palette; full-bleed rows separated by hairlines, no cards. Press 100 ms at scale 0.96; state 200 ms; movement on a spring (response 0.4 s, damping 0.86). Reduced motion: durations → 0, fades → 100 ms.

## Signature surfaces (ADR-0007)

| Surface | Spec |
|---|---|
| History (home) | huge numeral of verified actions; newest entries brightest, older ones step down the fade ramp; each entry: what, where, outcome (✓ ⚠ ◌), when. Empty: one sentence. |
| API setup | numbered rows per capability (speech to text, reasoning, text to speech, vision); state in mono caps; key stored in OS secure storage; connection test shows the real result. |
| Desktop palette | Ctrl + Alt + Space (Windows); 680 × ≤480, 120 from the top of the active display, radius 24, native material. |
| Phone edge light | both volume keys toggle listening; 3-unit core + 28-unit glow; opacity 0.15–0.9 following the real microphone level. |
