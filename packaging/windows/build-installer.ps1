<#
.SYNOPSIS
  Builds RelaySetup-<version>-win-x64.exe: one self-contained installer with the Relay desktop app inside.

.DESCRIPTION
  1. Publishes Relay.Desktop self-contained for win-x64 (Release, relay_core.dll built by cargo).
  2. Zips it as the installer payload.
  3. Publishes Relay.Setup as a single compressed self-contained exe with the payload embedded.

  The first run downloads the .NET 10 runtime packs from NuGet (one time, ~150 MB in the user's
  NuGet cache on C:). Output goes to packaging\windows\out (git-ignored).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File packaging\windows\build-installer.ps1
#>
param(
    [string]$Configuration = "Release"
)
$ErrorActionPreference = "Stop"
$repo = (Resolve-Path "$PSScriptRoot\..\..").Path
$win = Join-Path $repo "apps\windows"
$out = Join-Path $PSScriptRoot "out"
$app = Join-Path $out "app"
$payload = Join-Path $out "relay-payload.zip"

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory -Force $app | Out-Null

Write-Host "Publishing Relay (self-contained, win-x64)..."
dotnet publish "$win\src\Relay.Desktop\Relay.Desktop.csproj" -c $Configuration -r win-x64 --self-contained true `
    -p:PublishReadyToRun=true -o $app -nologo
if ($LASTEXITCODE -ne 0) { throw "Publishing Relay failed." }
foreach ($required in "Relay.exe", "relay_core.dll", "Assets\relay.ico", "Assets\relay-wordmark.pathdata.txt") {
    if (-not (Test-Path (Join-Path $app $required))) { throw "Published app is missing $required." }
}

Write-Host "Packing the app..."
Compress-Archive -Path (Join-Path $app "*") -DestinationPath $payload -CompressionLevel Optimal

Write-Host "Publishing the installer..."
$setupOut = Join-Path $out "setup"
dotnet publish "$win\src\Relay.Setup\Relay.Setup.csproj" -c $Configuration -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:RelayPayload="$payload" -o $setupOut -nologo
if ($LASTEXITCODE -ne 0) { throw "Publishing the installer failed." }

[xml]$props = Get-Content (Join-Path $win "Directory.Build.props")
$version = $props.Project.PropertyGroup.Version
$final = Join-Path $out "RelaySetup-$version-win-x64.exe"
Move-Item (Join-Path $setupOut "RelaySetup.exe") $final
$hash = (Get-FileHash $final -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $(Split-Path $final -Leaf)" | Set-Content -Encoding ascii "$final.sha256"
Write-Host "Done: $final"
Write-Host "SHA-256: $hash"
Write-Host "Not code-signed: Windows SmartScreen will warn until a code-signing certificate is used."
