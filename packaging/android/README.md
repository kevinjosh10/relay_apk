# packaging/android

**Android packaging.** APKs are built by `.github/workflows/release.yml` for every `v*` tag and attached to the GitHub Release.

- Owning phase: 14
- Status: release workflow written 2026-11-29; first run is the `v0.1.0` tag.

## Release signing (owner)

Without a keystore the release ships a debug-signed `Relay-<version>-android-debug.apk`. To ship release-signed APKs, add these repository secrets (Settings → Secrets and variables → Actions). The keystore is never committed.

| Secret | Value |
|---|---|
| `RELAY_KEYSTORE_BASE64` | the `.jks` file, base64-encoded |
| `RELAY_KEYSTORE_PASSWORD` | keystore password |
| `RELAY_KEY_ALIAS` | key alias |
| `RELAY_KEY_PASSWORD` | key password |

Keep the keystore safe: every future update must be signed with the same key.
