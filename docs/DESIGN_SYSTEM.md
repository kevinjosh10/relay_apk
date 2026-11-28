# Design system

Status: **Phase 0 — brand inspection complete; tokens, typography and assets land in Phase 1a.**

## Brand inspection (Phase 0)

Supplied asset: one raster logo, white mark on a black field, ~760 × 662 px. No font files or colour references were supplied.

Observations:

- The mark shows two figures in motion, hand in hand — one reaching back and pulling the other forward. It reads as *assistance* and *handoff*, which is the product's meaning.
- The mark is strictly **monochrome**. That is an accessibility asset: it reproduces identically in light, dark and forced-colour (Windows High Contrast) modes, and never depends on colour to be recognised.
- The forms are organic and hand-drawn, with no straight segments. Typography should be humanist rather than geometric so text and mark feel like one voice.

Rules carried forward:

1. The logo is preserved as supplied. Derived assets (transparent PNGs, launcher icons, any vector trace) are reproductions for technical formats and are labelled as such; a vector trace stays "pending owner review" until approved.
2. Colour never carries meaning on its own (WCAG 1.4.1). Every state has a text or shape signal too.
3. The mark is always rendered as a single colour: foreground-on-background in the current theme.

## Owner direction (2026-11-28)

- **Colour: black and white only.** The interface is monochrome. States (error, destructive, success, selected) are signalled by icon, text, weight and shape — never by hue. This matches the mark and makes WCAG 1.4.1 automatic.
- **Shape, controls and motion take X (Twitter)'s current UI as the reference:** fully rounded pill buttons, filled-primary / outlined-secondary hierarchy, circular avatar-style containers, hairline dividers instead of cards, a large circular primary action, short and restrained motion.
- **Fonts:** pending owner confirmation. X's own typeface (Chirp) is proprietary and cannot be bundled, so an openly licensed alternative is chosen.
