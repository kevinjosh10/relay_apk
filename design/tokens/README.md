# design/tokens

**Design tokens.** `tokens.json` is the single source for colour roles (neutral charcoal default + high contrast, greys only), typography (General Sans, DM Mono), spacing, radii, sizes, strokes, motion (incl. spring), desktop palette and phone edge-light specs. See `docs/DESIGN_SYSTEM.md` and ADR-0006.

- Owning phase: 1a
- Status: source + generator in place (v4.0.0); 26 contrast checks pass. Kotlin output compiled in Phase 1c; XAML and Swift outputs unverified until their apps compile (Phase 1d CI).

```
uv run --no-project python -P scripts/design/generate_tokens.py          # validate + regenerate
uv run --no-project python -P scripts/design/generate_tokens.py --check  # CI: fail if generated/ is stale
```

Never edit `generated/` by hand.
