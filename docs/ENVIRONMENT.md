# Development environment — Phase 0 validation

Captured **2026-11-28** on the primary development machine by direct inspection (tool presence, `--version` output, SDK directories, local Gradle cache). Nothing below is assumed.

## Machine

| Item | Value |
|---|---|
| OS | Windows 11 Home Single Language 10.0.26300 |
| CPU | AMD Ryzen 9 270 w/ Radeon 780M Graphics — 8 cores / 16 threads |
| RAM | 15.3 GB |
| GPU | AMD Radeon 780M (integrated; 512 MB dedicated, shares system memory) |
| Disk | `C:` 86.4 GB free · `D:` 16.3 GB free (repository lives on `D:`) |

Implications for local inference (Phase 3/8): 15 GB of shared RAM rules out large local LLMs. Realistic local targets are small quantized models (≈1–4B parameters, Q4) and Whisper `base`/`small`. The 780M iGPU may accelerate through Vulkan (llama.cpp) but that is unverified; CPU fallback is mandatory. Nothing about NPU/GPU compatibility is assumed — it gets benchmarked.

## Toolchain

| Tool | Found | Status |
|---|---|---|
| git | 2.53.0.windows.1 | ok |
| Git Credential Manager | system `credential.helper=manager` (`C:/Program Files/Git/etc/gitconfig`) | ok — push auth confirmed at first push |
| GitHub CLI (`gh`) | not installed | not required |
| Node.js | v24.14.1, npm 11.17.0, pnpm | ok |
| Python | 3.14.4 — numpy 2.4.4, opencv-python 5.0.0.93, pillow 12.3.0, scipy 1.17.1, fonttools 4.62.1, jsonschema 4.26.0 | ok |
| Rust | rustc 1.97.0; installed target `x86_64-pc-windows-msvc` only | ok for host builds; Android targets not yet installed |
| JDK | Oracle 25.0.2 (on `PATH`), Adoptium 25.0.3 (`JAVA_HOME`), Adoptium 17.0.20, Android Studio JBR 25.0.3 | ok |
| Gradle | no global install; wrapper distributions cached: 8.14.3, 9.2.0, 9.3.1, 9.7.1 | ok via wrapper |
| Android SDK | `ANDROID_HOME=C:\Users\poola\AppData\Local\Android\Sdk`; platforms android-34/36/36.1; build-tools 34.0.0–37.0.0; NDK 27.1.12297006; CMake 3.22.1; adb; sdkmanager | ok |
| Android artifacts in local Gradle cache | AGP 8.12.0 / 8.13.0 / 8.13.2 · Kotlin Gradle Plugin 2.1.20 / 2.2.20 · Compose BOM 2025.08.00 | baseline for Phase 1c |
| .NET | `dotnet` host present, **no SDK** (`dotnet --list-sdks` returns nothing) | **blocks local Windows builds** |
| Windows SDK | 10.0.26100.0 | ok |
| Swift / Xcode | not available (Windows host) | macOS builds only via CI |
| ffmpeg | 9.0 full build | ok |

## Remote repository

- `https://github.com/nagasaipradhyumnapoola/relay_apk` — public. At Phase 0 it held one commit (`3a96891 Initial commit`) containing a one-line `README.md`. Work builds on top of that history; no force-push.
- Commits are authored as `Naga Sai <216139872+nagasaipradhyumnapoola@users.noreply.github.com>` (repo-local config) so a personal email never enters public history.

## Decisions taken from these findings

1. **Android toolchain baseline** = versions already proven on this machine (AGP 8.13.2, Kotlin 2.2.20, Compose BOM 2025.08.00), then upgraded deliberately once the foundation builds. Kotlin/Java toolchains are pinned in Gradle so builds do not depend on which JDK `JAVA_HOME` names.
2. **Windows and macOS verification path** = GitHub Actions (`windows-latest`, `macos-latest`) until local toolchains exist. A platform is never marked as building without a log.
3. **Asset pipeline in Python** (Pillow, OpenCV, fonttools) — already installed, no new dependencies.
4. **Model storage** stays off `D:`; only manifests and checksums live in the repo.

## Open blockers

| Blocker | Impact | Resolution path |
|---|---|---|
| No .NET SDK | Cannot compile/run the WinUI 3 app locally | Install .NET 10 SDK (needs owner approval: ~250 MB download). Meanwhile CI builds it. |
| No Mac | Cannot compile, run, sign or notarize the macOS app locally | CI macOS runner for builds; Developer ID signing + notarization need the owner's Apple Developer credentials. |
| Test devices not enumerated | Android verification limited to what is attached | Phase 1c checks `adb devices` and available AVDs. |
| No provider API keys | Cloud adapters cannot be verified end-to-end | Phase 2 asks for keys per provider; until then adapters stay *unverified*. |
| `D:` has 16 GB free | Build outputs + models could exhaust it | Keep Gradle/cargo caches and models on `C:` defaults. |
