# Release checklist

Every item needs evidence (log, report, signed artifact hash) linked in `PROGRESS.md` before a public release. Debug builds are never published as releases.

## All platforms

- [ ] Version bumped consistently; changelog written.
- [ ] All applicable acceptance scenarios run on this platform; results in `TEST_MATRIX.md`.
- [ ] Standalone validation: other devices off, sync off, backend unreachable.
- [ ] Offline validation: network interfaces disabled, no API keys.
- [ ] Accessibility evaluation with the platform screen reader; findings fixed or recorded.
- [ ] Security review of changes; dependency scan clean or exceptions recorded.
- [ ] Third-party licence audit (code, fonts, models) — `design/brand/fonts/*/LICENSE` and model licences included in the distribution.
- [ ] Data migrations tested from the previous release; rollback-safe.
- [ ] Release checksums and dependency manifest published.
- [ ] Repository licence chosen by the owner.

## Android

- [ ] Reproducible `assembleRelease` / `bundleRelease` from a clean checkout.
- [ ] Release signing with the owner's keystore (never committed).
- [ ] Permissions documented; Play accessibility-service declaration prepared if applicable.
- [ ] ABI splits / native libraries verified on arm64 hardware.

## Windows

- [ ] Self-contained build; MSIX and/or installer; Start menu entry; clean uninstall.
- [ ] Code-signed with the owner's certificate.
- [ ] Runs without administrator rights.

## macOS

- [ ] APP bundle + DMG; hardened runtime; minimal entitlements.
- [ ] Developer ID signed, notarized and stapled — with the notarization log as evidence.
