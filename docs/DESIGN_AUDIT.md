# Design audit log

Each round: what was rendered, how it was inspected, what was wrong, what changed. Evidence is real renders (the island renders itself via `RELAY_SNAPSHOT_DIR`, so no other screen content is captured).

## 2026-11-28 — Windows shell, round 1

Inspected: workspace window (PrintWindow capture of Relay's own window), island states off / working / step 1 of 1 / finished card / asking / listening (self-rendered snapshots), UI Automation tree.

| Finding | Severity | Fix |
|---|---|---|
| Pills rendered as ellipses (WPF does not clamp corner radius) | high | capsule radius bound to half the actual height |
| Light default scrollbar on the dark surface | medium | 6-unit dark capsule thumb, no arrows |
| Time column touching the scrollbar | low | right margin |
| Island invisible to screen readers (Border has no automation peer) | high | `Island` element exposed as a named Button with Invoke |
| "Not done" glyph (en dash) sat low and read as an underscore | low | true minus sign U+2212 |
| Listening meter flat during the test | — (correct) | nobody was speaking; the meter shows the real level, not a fake waveform |

Verified after fixes: island reachable via UIA, name tracks state ("listening off…" → "listening."), Invoke toggles listening; all workspace controls named.

Open for next round: multi-monitor placement (currently primary work area), high-contrast variant of the shell, reduced-motion pass on real hardware, NVDA/Narrator walkthrough by a person.
