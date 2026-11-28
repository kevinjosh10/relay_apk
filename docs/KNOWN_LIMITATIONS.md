# Known limitations

Honest constraints on what Relay can do, and why. Kept current as phases land.

## Platform policy and OS boundaries (permanent)

- **Android — Play policy.** Autonomous use of `AccessibilityService` must qualify as an accessibility tool and pass Google Play review. Universal Mode on Android must use supported integrations; it cannot assume blanket accessibility-service automation.
- **Android — protected windows.** Apps marking windows `FLAG_SECURE` (banking, payments, some media) cannot be captured. Relay reports that it cannot see them; it never works around it.
- **Android — microphone.** Background capture needs a visible foreground service; always-on wake word is constrained by OS power and privacy rules.
- **Windows — integrity boundaries.** UAC prompts, the secure desktop and higher-integrity windows are not observable or automatable by a normal-privilege app. Relay hands control to the user there.
- **Windows — notifications.** Reading other apps' notifications requires package identity (MSIX) and user permission.
- **macOS — notifications.** There is no supported public API to read other apps' notifications. Notification Intelligence on macOS is limited to what is visible via accessibility.
- **macOS — permissions.** Accessibility, Screen Recording, Microphone and Automation are granted by the user in System Settings; Relay can guide but not grant them.
- **All platforms.** Relay never bypasses CAPTCHAs, authentication challenges or anti-bot protections, and never captures OTPs, UPI/banking PINs or device-unlock secrets. Payments always end in the official app's own authentication.

## Current engineering state (changes as work lands)

- No features implemented yet (Phase 0).
- Windows app cannot be built locally until the .NET SDK is installed; macOS app cannot be built locally at all (CI only).
- macOS distribution builds need the owner's Apple Developer ID for signing and notarization; Windows release signing needs a code-signing certificate.
- No licence has been chosen for the repository; until the owner chooses one, all rights are reserved.
