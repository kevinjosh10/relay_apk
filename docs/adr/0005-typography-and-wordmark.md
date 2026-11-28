# ADR-0005: Typography and wordmark

- Status: accepted (owner choices, 2026-11-28)
- Date: 2026-11-28

## Context

The owner supplied references (an editorial list UI, the Aeonik type specimen, Noctra) and asked that type follow them. Options were rendered side by side on the project's charcoal ground and the owner chose by eye. Earlier choices in the same session (Geist, X's Chirp via system fonts, Instrument Serif headings, a slab wordmark) were superseded.

## Decision

| Use | Typeface | Licence | How it ships |
|---|---|---|---|
| Numerals, display, titles, text | **General Sans** (stands in for the paid Aeonik) | ITF Free Font License 2.0 | **Embedded in apps; never committed.** Fetched per machine/CI by `scripts/brand/fetch_fonts.py` from Fontshare, SHA-256 checked against `design/brand/fonts/fonts.manifest.json` |
| Uppercase labels, codes | **DM Mono** | SIL OFL 1.1 | committed (`design/brand/fonts/dm-mono/`) |
| Wordmark "relay" | **Lexend** 700 → vector outlines | SIL OFL 1.1 | an SVG path; font kept only to regenerate it |

## Licence obligations (General Sans, FFL 2.0 — read in full 2026-11-28)

- Allowed: commercial use; embedding in mobile and desktop applications (§01).
- Forbidden: distributing the font files through any repository, public server or platform (§02) — hence gitignored and fetched; modifying, subsetting or converting the files (§02, §05) — ship the official TTF as-is; letting third parties pick the font in their own content (§02).
- Contributors and CI each obtain their own copy from Fontshare (§02 "must obtain their own copy").

## Consequences

- Builds need network access once to fetch General Sans; offline builds use a pre-fetched copy.
- General Sans and DM Mono are Latin; Indic text falls back to OS fonts.
- If the owner later licenses Aeonik, only the `sans` family token and the fetch manifest change.
