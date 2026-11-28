# ADR-0008: Windows desktop shell in WPF (not WinUI 3)

- Status: accepted
- Date: 2026-11-28

## Context

The owner asked for an always-on-top notch at the top of the screen that grows to show progress, drops finished tasks underneath, and asks yes/no questions — with Apple-grade motion. That surface must be:

1. a per-pixel transparent window whose empty pixels pass clicks through to the desktop;
2. always on top, out of Alt+Tab, and **never take keyboard focus** (otherwise "type hello" would type into Relay);
3. reachable by NVDA and Narrator.

The directive names WinUI 3 / Windows App SDK. The current SDK line is 2.x (2.7.0); per-pixel transparent, non-activating top-level windows are not a first-class WinUI 3 capability, and the tray library considered (`H.NotifyIcon.WinUI`) targets SDK 1.6.

## Decision

Build the Windows shell (notch, workspace, tray) in **WPF on .NET 10**:

- `AllowsTransparency` layered windows give exact per-pixel alpha and click-through on empty pixels.
- `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW` keeps the notch from stealing focus or appearing in Alt+Tab.
- Mature UI Automation peers; custom peers where needed (the island is exposed as a named button with Invoke).
- No Windows App SDK runtime to bundle → smaller installer, matching the owner's hardware-independence / lightweight directive.
- Tray via `System.Windows.Forms.NotifyIcon` (in-box, reliable).

The engine (`Relay.Engine`) is UI-framework-agnostic; a WinUI front end can be added later without engine changes.

## Consequences

- Motion is implemented with a small spring integrator on the composition clock (`Motion/Spring.cs`) rather than WinUI's composition animations.
- WPF does not clamp corner radii like CSS; capsules bind their radius to half their actual height.
- Revisit if WinUI 3 gains first-class transparent, non-activating windows and the SDK runtime can be shipped small.
