# Accessibility specification

Relay's users include people who cannot see the screen at all. Accessibility is the product, not a compliance layer. These are acceptance requirements for every screen on every platform.

## Baseline

- **WCAG 2.2 Level AA** as the floor for all UI; **AAA contrast (7:1)** for body text in the default themes; high-contrast themes honour the OS setting.
- Every function is reachable by **voice**, by the **platform screen reader** (TalkBack, NVDA, Narrator, VoiceOver) and by **keyboard** (desktop) or switch/keyboard (Android).
- Relay never requires locating a small icon visually.

## Screen readers

- Every control has an accessible name, role, state and (where useful) hint. Names describe purpose, not appearance.
- Reading order follows visual order; focus order is predictable; focus is restored after dialogs, overlays and app switches.
- Live updates use the platform's polite/assertive live-region mechanisms; consequential changes are assertive, routine changes polite.
- Relay's own speech and the screen reader must not talk over each other: Relay detects an active screen reader and coordinates (ducking, queueing or routing through the screen reader's announcement API) — verified per reader (scenario 64, 65).

## Visual

- Text scales to at least 200% without loss of content or function; layouts reflow.
- Minimum target size 48×48 dp (Android) / 44×44 pt (macOS) / 40×40 epx (Windows) for primary controls; the main voice control is much larger.
- Focus indicators ≥ 3:1 against adjacent colours and at least 2 px thick.
- Light, dark and high-contrast themes; system forced-colours modes are respected, not overridden.

## Motion and timing

- Reduced-motion preference disables non-essential animation; essential transitions become fades or cuts.
- No time limits on authorization prompts unless security requires expiry — and then the remaining time is announced and extendable.

## Audio and haptics

- Every sound has a non-audio equivalent (visual state + optional haptic); every visual state has a spoken equivalent.
- Earcons are short, distinguishable and user-adjustable.

## Verification

| Platform | Automated | Manual |
|---|---|---|
| Android | Compose UI tests with semantics assertions; Accessibility Test Framework checks | TalkBack walkthroughs, switch access, font scale 200% |
| Windows | UIA-based tests; Accessibility Insights for Windows (FastPass + assessment) | NVDA and Narrator walkthroughs, keyboard-only, High Contrast |
| macOS | XCTest accessibility audits (`performAccessibilityAudit`) | VoiceOver walkthroughs, Full Keyboard Access, Increase Contrast |

Developer blindfold testing is a smoke test only. Real evaluation involves blind and low-vision participants with consent (`PRODUCT_SPEC.md` §46).
