# Component library

Implemented components and where they live. Every component is wired to real engine state.

## Windows (WPF, `apps/windows/src/Relay.Desktop`)

| Component | File | Behaviour | Accessibility |
|---|---|---|---|
| Island (notch) | `Notch/Island.cs`, `Notch/NotchWindow.xaml` | black capsule; shapes: starting, off, listening (real mic level), working (step n/total + honest progress), asking (Yes/No), shortcut unavailable; click = toggle listening / stop current request | UIA Button with state-specific name; Invoke = click; polite/assertive live region for progress and questions |
| Finished-task card | `NotchWindow.ShowToast` | ✓ done · ! failed · − not done · ◌ not confirmed; description + what Relay said; 4.5 s, hover pauses | named with outcome; announced (assertive on failure) |
| Pill / Filled pill | `Theme.xaml` `Pill`, `FilledPill` | capsule radius = half height; press scale 0.97 | 2-unit focus ring |
| Chip (radio) | `Theme.xaml` `Chip` | tabs, providers, models; selected = filled + outline (never tone alone) | RadioButton semantics, focus ring |
| Label | `Theme.xaml` `Label` | DM Mono 12, uppercase text | real text, not small-caps |
| History row | `WorkspaceWindow.Row` | newest brightest, older rows step down the grey ramp; outcome badge, detail, time | row name reads outcome, time and detail |
| Command box | `WorkspaceWindow.xaml` | type any request; same pipeline as voice | Edit with name "Type a command, then press Enter" |
| Provider setup | `WorkspaceWindow.xaml` | provider chips, key (Credential Manager), cloud toggle, real connection test, model chips from the provider | all controls named |
| Tray menu | `App.xaml.cs` | Open Relay · Start/Stop listening · Quit | native menu |

## Pending

Android (Compose) edge light, task-complete pop and home; macOS (SwiftUI) menu bar and island; website components.
