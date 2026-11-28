# Releases

Every version is a git tag `vX.Y.Z` and a GitHub Release built by `.github/workflows/release.yml` (Windows installer + Android APK + SHA-256 files). Before tagging: bump `<Version>` in `apps/windows/Directory.Build.props` and `versionName`/`versionCode` in `apps/android/app/build.gradle.kts`, and add `docs/releases/vX.Y.Z.md` (the workflow refuses a tag without it). 0.x releases are marked pre-release.
