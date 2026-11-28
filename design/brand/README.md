# design/brand

**Brand assets.** Logo master, derived formats, wordmark, fonts and licences.

- Owning phase: 1a
- Status: in place (see `docs/PROGRESS.md`). Mark vector trace pending owner review.

## Mark

| File | What | Provenance |
|---|---|---|
| `logo/relay-mark-original.png` | master as supplied (760 × 662, white on black) | SHA-256 `e70822bd3ac51d5a5f4b586e6e9988534f3e8d3941ebd577206a476a14760e51` |
| `logo/derived/relay-mark-white.png`, `relay-mark-black.png` | mark on transparent, 1024 px | `scripts/brand/build_logo_assets.py` |
| `logo/derived/relay-app-icon-1024.png` | app-icon master | same |
| `logo/derived/relay-mark.svg` + `.pathdata.txt` | vector trace, `currentColor`, **pending owner review** | same; IoU 0.994 (`trace-report.json`) |

## Wordmark

`wordmark/relay-wordmark.svg` (+ `.pathdata.txt`): lowercase "relay", Lexend 700 outlined by `scripts/brand/build_wordmark.py`, matched to the owner's reference after comparing Outfit, Urbanist, Lexend, Plus Jakarta Sans and Manrope.

## Fonts

See `fonts/fonts.manifest.json` and ADR-0005.

| Family | Role | Licence | In git? |
|---|---|---|---|
| General Sans | numerals, display, text | ITF FFL 2.0 | **no** — run `uv run --no-project python -P scripts/brand/fetch_fonts.py` |
| DM Mono | uppercase labels | OFL 1.1 | yes |
| Lexend | wordmark source only | OFL 1.1 | yes |
