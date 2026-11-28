"""Download fonts that may be embedded in Relay's apps but not redistributed publicly.

Reads design/brand/fonts/fonts.manifest.json, downloads every 'fetched' font from its official
source into design/brand/fonts/ (gitignored), and verifies SHA-256 prefixes so a changed upstream
file is noticed instead of silently shipped.

Run: uv run --no-project python -P scripts/brand/fetch_fonts.py
Standard library only.
"""
from __future__ import annotations

import hashlib
import io
import json
import pathlib
import sys
import urllib.request
import zipfile

ROOT = pathlib.Path(__file__).resolve().parents[2]
FONTS = ROOT / "design/brand/fonts"


def main() -> None:
    manifest = json.loads((FONTS / "fonts.manifest.json").read_text(encoding="utf-8"))
    failures = []
    for font in manifest["fonts"]:
        if font["mode"] != "fetched":
            continue
        req = urllib.request.Request(font["source"], headers={"User-Agent": "relay-build"})
        archive = zipfile.ZipFile(io.BytesIO(urllib.request.urlopen(req, timeout=120).read()))
        for member, target in font["files"].items():
            out = FONTS / target
            out.parent.mkdir(parents=True, exist_ok=True)
            out.write_bytes(archive.read(member))
            expected = font.get("sha256_prefix", {}).get(target)
            actual = hashlib.sha256(out.read_bytes()).hexdigest()
            status = "ok" if not expected or actual.startswith(expected) else "HASH MISMATCH"
            if status != "ok":
                failures.append(f"{target}: expected {expected}…, got {actual[:16]}…")
            print(f"{font['family']}: {target} {status}")
    if failures:
        sys.exit("upstream font changed — review the new file and licence, then update the manifest:\n  "
                 + "\n  ".join(failures))


if __name__ == "__main__":
    main()
