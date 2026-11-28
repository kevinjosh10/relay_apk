# Language matrix

Priority languages from `PRODUCT_SPEC.md` §15. Every capability cell is **unverified** until a provider or local model is exercised in that language (Phase 2–3). "Offline" means verified with networking disabled — never inferred from documentation.

| Language | Script | Code | Recognition | Synthesis | Translation | Code-switching | Offline STT | Offline TTS |
|---|---|---|---|---|---|---|---|---|
| English | Latin | en | unverified | unverified | unverified | — | unverified | unverified |
| Hindi | Devanagari | hi | unverified | unverified | unverified | Hinglish: unverified | unverified | unverified |
| Telugu | Telugu | te | unverified | unverified | unverified | Telugu-English: unverified | unverified | unverified |
| Tamil | Tamil | ta | unverified | unverified | unverified | Tanglish: unverified | unverified | unverified |
| Kannada | Kannada | kn | unverified | unverified | unverified | unverified | unverified | unverified |
| Malayalam | Malayalam | ml | unverified | unverified | unverified | unverified | unverified | unverified |
| Marathi | Devanagari | mr | unverified | unverified | unverified | unverified | unverified | unverified |
| Bengali | Bengali | bn | unverified | unverified | unverified | unverified | unverified | unverified |
| Gujarati | Gujarati | gu | unverified | unverified | unverified | unverified | unverified | unverified |
| Punjabi | Gurmukhi | pa | unverified | unverified | unverified | unverified | unverified | unverified |
| Odia | Odia | or | unverified | unverified | unverified | unverified | unverified | unverified |

## Script rendering and font fallback

Relay's Latin brand typeface does not cover Indic scripts; text in those scripts falls back to each platform's native fonts (see `DESIGN_SYSTEM.md`). Rendering checks per platform are recorded here as they are performed.

| Script | Android | Windows | macOS |
|---|---|---|---|
| Devanagari | unverified | unverified | unverified |
| Telugu | unverified | unverified | unverified |
| Tamil | unverified | unverified | unverified |
| Kannada | unverified | unverified | unverified |
| Malayalam | unverified | unverified | unverified |
| Bengali | unverified | unverified | unverified |
| Gujarati | unverified | unverified | unverified |
| Gurmukhi | unverified | unverified | unverified |
| Odia | unverified | unverified | unverified |

## Rules

- Names, addresses, contact identifiers, currency, dates and numbers are preserved exactly; ambiguous consequential values are clarified, never guessed.
- Pronunciation dictionaries are per user and local by default.
- Degradation (e.g. preferred voice lacks a language) is announced in the user's preferred language.
