# Motion system

Sources: `apple-design` (WWDC *Designing Fluid Interfaces*), `emil-design-eng`, `choreograph`, owner references. Tokens: `design/tokens/tokens.json` → `motion`.

## Rules

1. **Every motion has a purpose**: state change, spatial continuity, feedback. No decoration, no fake waveforms, no invented progress.
2. **Springs, critically damped by default** (damping 1.0, response 0.3–0.4 s). Bounce only after a gesture that carried momentum.
3. **Interruptible**: new targets start from the current on-screen value and velocity (`Spring` keeps both). Nothing waits for an animation to finish.
4. **Enter and exit along the same path**: finished-task cards drop from under the island and tuck back up the same way.
5. **Frequency decides animation**: things done hundreds of times a day (hotkey toggles) react instantly — the island morph is short and never blocks input; occasional events (a finished task) get the full toast motion.
6. **Same frame for sound and sight**: the earcon plays at the moment of the state change the island shows.
7. **Reduced motion** (Windows "Show animations" off): springs snap, the progress sweep is removed, content still cross-fades.

## Values in use (Windows shell)

| Element | Motion |
|---|---|
| Island size morph | spring, response 0.32 s, damping 1.0, width and height independent |
| Island content swap | cross-fade: out 90 ms, in 160 ms ease-out after a 60 ms lead so the shape moves first |
| Progress fill | spring, response 0.4 s, target = finished steps / total steps (never a guess) |
| Working-step sweep | linear, constant speed, only inside the current step's segment; signals "working", not a percentage |
| Level meter | 7 bars, spring response 0.12 s, driven by the recognizer's real microphone level |
| Finished-task card | enter: y −14 → 0, scale 0.96 → 1, opacity 0 → 1 (response 0.38 / 0.25); stays 4.5 s, paused while hovered; exits the same way |
| Pill press | scale 0.97 in 100 ms, release 160 ms |

## Phone (pending the Android app)

- **Edge light** (owner reference: multicolour glow along the screen edges): opacity follows the real microphone level; idle presence is a dim steady line; reduced motion keeps a static line. The colour glow is the one place the owner's reference introduces colour.
- **Task-complete pop**: a notch-shaped pop at the top of the screen, same spring and same-path rules as the desktop cards.
- **Liquid "a"**: the doubled, melting `a` from the owner's wordmark reference plays once when a task starts or finishes; the static wordmark is plain "relay".
