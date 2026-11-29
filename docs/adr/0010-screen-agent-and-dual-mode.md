# ADR-0010: Screen agent (look → act → look) and one engine for two modes

- Status: accepted (2026-11-29)
- Context: the owner tested v0.1 and found Relay could open apps but not work *inside* them ("switch to selfie", "open the 3rd conversation and say hi"), could not do multi-step tasks, and should act like an assistant from a natural, possibly mis-heard request. Then: PRODUCT_SPEC Addendum E (Normal + Accessibility Mode on the same intelligence).

## Decision

1. **Perception is the accessibility tree, not pixels.** Android: AccessibilityService nodes; Windows: UI Automation (what TalkBack, NVDA and Narrator read). Each platform builds a numbered, text-only snapshot of the app in front (role, label, states), never Relay's own windows; password text is never read.
2. **Agent loop.** Anything relay-core can't run directly becomes a goal. Each turn the model gets the goal, the step log with observed outcomes, and the snapshot (only after the user's one-time consent), and proposes ≤ 3 steps. Relay fills each step's element **label and role from the real snapshot** (never from the model), relay-core validates and authorizes, the executor acts and verifies (screen/foreground change, field read-back), and the loop repeats (≤ 20 turns, stops when stuck).
3. **"Done" is checked, not trusted.** A deterministic rule refuses "done" while a drafted message hasn't had a Send-type press succeed, or while the switch the user asked to flip still shows the opposite state; then an independent model check compares the claim with the screen and the real step log.
4. **Policy on real labels.** relay-core judges presses by the element's name (send, pay, delete, order, allow, sign out … → always confirmed; message previews inside list rows don't count); model-filled fields and Enter are read back; password fields can never be filled.
5. **compose_message** opens a draft (SMS/email intents, `mailto:` on Windows) because some apps hide their text box from the accessibility tree until focused; sending is still a separate, confirmed press.
6. **Two modes, one engine.** Mode is a presentation/interaction layer over the same assistant: Accessibility Mode adds spoken Delta announcements after every step (4 narration levels), haptics, voice exploration (next / previous / press this / read everything / more or less detail / repeat / slower / faster / pause) and a screen-reader hand-off (NVDA/Narrator speak via UIA notifications; TalkBack stream on Android); Normal Mode adds element highlighting and visual transcripts. Switching never touches History, keys or providers.

## Consequences

- Works in apps Relay has never seen, with no per-app code; quality depends on the model (free routers vary) and on how well each app exposes accessibility info.
- Screen contents leave the device only to the user's chosen provider, after consent; the consent can be revoked in settings.
- Evidence and limits: `docs/PROGRESS.md`, `tests/android/` (100 real-device scenarios checked against device state).
