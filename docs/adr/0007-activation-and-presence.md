# ADR-0007: Activation, always-on listening and presence

- Status: accepted (owner direction 2026-11-28); macOS default shortcut pending owner choice
- Date: 2026-11-28

## Context

The owner wants a hardware/keyboard toggle for always-on listening: both volume keys together on phones, Ctrl+Alt+Space on laptops; a top-of-screen palette on desktop; an edge light on phones while Relay is present. The directive requires wake/always-on behaviour to be optional, transparent and within OS rules (§16, §23).

## Decision

**Toggle semantics.** One gesture turns always-on listening on; the same gesture turns it off. While on, Relay's presence is always visible (edge light / palette indicator) and, on Android, a foreground-service notification. A partial transcript never authorizes anything (unchanged).

**Android.**
- Detection: Relay's AccessibilityService requests key-event filtering and treats volume-up and volume-down pressed within a short window as the toggle; those two events are consumed so volume does not change. Single presses pass through untouched.
- Fallback: Android's built-in accessibility shortcut (hold both volume keys) can be assigned to Relay.
- Listening runs in a foreground service of type `microphone` with a visible notification.
- Edge light: an accessibility overlay along all screen edges; its intensity follows the real microphone level (`edgeLight` tokens). With reduced motion it is a constant thin line.

**Windows.** `RegisterHotKey` for Ctrl+Alt+Space (rebindable). Opens the palette: a borderless top-centre window on the active display (`component.palette*` tokens), Mica/Acrylic backdrop, spring motion.

**macOS.** Same palette (vibrancy / Liquid Glass where available). **Ctrl+Option+Space is not used as the default**: Control+Option is the VoiceOver modifier, so VO+Space is VoiceOver's "activate" command, and the same chord switches input sources. Taking it would break the primary control for blind Mac users. A non-conflicting default is chosen with the owner; the shortcut is always rebindable.

## Unverified / risks (to resolve on hardware)

- Whether volume-key events reach the accessibility service with the screen off or locked (expected: no; then the toggle works while the screen is on).
- Starting a microphone foreground service from an accessibility key event on Android 14+ (background start and while-in-use microphone rules).
- OEM variations (side keys, Bixby/assistant bindings) and conflicts with TalkBack's own volume-key shortcuts.
- Ctrl+Alt+Space conflicts with specific Windows IMEs or apps; registration failure is reported to the user, never silently ignored.
