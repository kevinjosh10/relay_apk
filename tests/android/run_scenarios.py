"""
Runs Relay's Android end-to-end scenarios on an emulator or test phone over adb.

Each scenario is one thing a person would say ("text the third conversation hi"). The runner types it
into Relay's debug build (no microphone), answers Relay's confirmation questions with "yes", waits until
Relay says it finished, and then checks the REAL result on the device — the SMS sent box, system
settings, the app in front, text on screen — not Relay's own report. Results go to a JSONL file.

Usage:  python -P tests/android/run_scenarios.py [--only 1-10] [--out results.jsonl]
Needs:  debug APK installed, Relay's accessibility service on, a reasoning provider reachable from the
        device (default: FreeLLMAPI on the host at http://10.0.2.2:31415/v1 with the key stored in
        Windows Credential Manager as Relay/provider/custom — read in memory, never printed).
"""
from __future__ import annotations

import argparse
import ctypes
import json
import os
import re
import shlex
import subprocess
import sys
import time
from ctypes import wintypes
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
from scenarios import SCENARIOS, SEED_SMS  # noqa: E402

ADB = str(Path(os.environ.get("LOCALAPPDATA", "")) / "Android/Sdk/platform-tools/adb.exe")
PKG = "app.relay.android"
RECEIVER = f"{PKG}/app.relay.debug.TestReceiver"


def adb(*args: str, timeout: int = 60) -> str:
    r = subprocess.run([ADB, *args], capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=timeout)
    return r.stdout


def sh(cmd: str, timeout: int = 60) -> str:
    return adb("shell", cmd, timeout=timeout)


def read_credential(target: str) -> str | None:
    """Reads a generic credential from Windows Credential Manager (in memory only)."""
    class CREDENTIAL(ctypes.Structure):
        _fields_ = [("Flags", wintypes.DWORD), ("Type", wintypes.DWORD), ("TargetName", wintypes.LPWSTR),
                    ("Comment", wintypes.LPWSTR), ("LastWritten", wintypes.FILETIME), ("CredentialBlobSize", wintypes.DWORD),
                    ("CredentialBlob", ctypes.POINTER(ctypes.c_ubyte)), ("Persist", wintypes.DWORD),
                    ("AttributeCount", wintypes.DWORD), ("Attributes", ctypes.c_void_p), ("TargetAlias", wintypes.LPWSTR),
                    ("UserName", wintypes.LPWSTR)]
    advapi = ctypes.WinDLL("advapi32", use_last_error=True)
    p = ctypes.POINTER(CREDENTIAL)()
    if not advapi.CredReadW(target, 1, 0, ctypes.byref(p)):
        return None
    try:
        blob = bytes(p.contents.CredentialBlob[: p.contents.CredentialBlobSize])
        return blob.decode("utf-16-le") if len(blob) % 2 == 0 and b"\x00" in blob else blob.decode("utf-8")
    finally:
        advapi.CredFree(p)


def broadcast(action: str, extras: list[tuple[str, str, str]]) -> None:
    parts = ["am", "broadcast", "-a", action, "-n", RECEIVER]
    for kind, k, v in extras:
        parts += [kind, k, v]
    sh(" ".join(shlex.quote(x) for x in parts))


def configure(url: str, provider: str, model: str, mode: str = "normal") -> None:
    # A reinstall unbinds the accessibility service; toggling it re-binds.
    # The device reaches the host's FreeLLMAPI on its own loopback (more reliable than 10.0.2.2).
    adb("reverse", "tcp:31415", "tcp:31415")
    # Fresh process, started first (Android won't bind a stopped app's accessibility service), then re-bind.
    sh(f"am force-stop {PKG}")
    sh(f"am start -n {PKG}/app.relay.ui.MainActivity")
    time.sleep(3)
    ensure_accessibility()
    key = read_credential("Relay/provider/custom")
    if not key:
        sys.exit("No test key in Credential Manager (Relay/provider/custom).")
    broadcast("app.relay.debug.CONFIGURE", [("--es", "provider", provider), ("--es", "url", url), ("--es", "model", model),
                                            ("--es", "key", key), ("--ez", "cloud", "true"), ("--ez", "share", "true"),
                                            ("--ez", "autoyes", "true"), ("--es", "mode", mode)])
    time.sleep(1)
    print(adb("logcat", "-d", "-s", "RelayTest:I").strip().splitlines()[-1:])


SERVICE = f"{PKG}/app.relay.service.RelayAccessibilityService"


def ensure_accessibility() -> bool:
    """Relay's accessibility service must be bound for every scenario; repair it if Android dropped it."""
    for _ in range(3):
        if "label=Relay" in sh("dumpsys accessibility | grep 'Bound services'"):
            return True
        sh("settings put secure enabled_accessibility_services null")
        time.sleep(1)
        sh(f"settings put secure enabled_accessibility_services {SERVICE}")
        sh("settings put secure accessibility_enabled 1")
        time.sleep(3)
    print("warning: Relay's accessibility service would not bind", flush=True)
    return False


def reset_device() -> None:
    ensure_accessibility()
    sh("am broadcast -a android.intent.action.CLOSE_SYSTEM_DIALOGS")
    sh("input keyevent KEYCODE_HOME")
    time.sleep(1.5)


def seed() -> None:
    for number, text in SEED_SMS:
        adb("emu", "sms", "send", number, text)
        time.sleep(1)


# ------------------------------------------------------------------ checks (the real outcome)

def focus() -> str:
    m = re.search(r"mCurrentFocus=.*? ([\w.]+)/", sh("dumpsys window | grep mCurrentFocus"))
    return m.group(1) if m else ""


def screen_text() -> str:
    sh("uiautomator dump /sdcard/relay-ui.xml", timeout=30)
    xml = sh("cat /sdcard/relay-ui.xml")
    return " ".join(re.findall(r'(?:text|content-desc)="([^"]+)"', xml))


def sent_sms() -> str:
    return sh("content query --uri content://sms --projection type:body:address")


def check(spec: dict, spoken: str) -> tuple[bool, str]:
    kind = spec["type"]
    if kind == "focus":
        f = focus()
        return f == spec["pkg"], f"focus={f}"
    if kind == "setting":
        v = sh(f"settings get {spec['ns']} {spec['key']}").strip()
        return v == spec["value"], f"{spec['key']}={v}"
    if kind in ("setting_gt", "setting_ne"):
        v = sh(f"settings get {spec['ns']} {spec['key']}").strip()
        try:
            ok = float(v) > float(spec["value"]) if kind == "setting_gt" else v != spec["value"]
        except ValueError:
            ok = False
        return ok, f"{spec['key']}={v}"
    if kind == "content":
        out = sh(f"content query --uri {spec['uri']} --projection {spec['projection']}")
        ok = re.search(spec["regex"], out) is not None
        return ok, ("content ok" if ok else "content missing")
    if kind == "sms_sent":
        for _ in range(5):  # the SMS app writes the sent message a moment after sending
            if spec["text"].lower() in sent_sms().lower():
                break
            time.sleep(2)
        digits = lambda x: re.sub(r"\D", "", x)  # noqa: E731
        rows = [r for r in sent_sms().splitlines() if re.search(r"type=(2|4|5|6),", r)]
        hit = [r for r in rows if spec["text"].lower() in r.lower() and (not spec.get("to") or digits(spec["to"])[-7:] in digits(r))]
        return bool(hit), f"{len(hit)} matching outgoing"
    if kind == "screen":
        t = screen_text()
        ok = re.search(spec["regex"], t, re.I) is not None
        return ok, ("screen ok" if ok else f"screen lacks /{spec['regex']}/: {t[:160]}")
    if kind == "spoken":
        ok = re.search(spec["regex"], spoken, re.I) is not None
        return ok, ("reply ok" if ok else f"reply lacks /{spec['regex']}/")
    raise ValueError(kind)


# ------------------------------------------------------------------ run

def run(scenario: dict, timeout: int) -> dict:
    reset_device()
    for cmd in scenario.get("before", []):
        sh(cmd)
        time.sleep(1)
    adb("logcat", "-c")
    started = time.time()
    broadcast("app.relay.debug.COMMAND", [("--es", "text", scenario["say"])])
    finished = False
    log = ""
    while time.time() - started < timeout:
        time.sleep(3)
        log = adb("logcat", "-d", "-s", "Relay:I", "RelayTest:I")
        if "FINISHED" in log:
            finished = True
            break
    took = round(time.time() - started, 1)
    time.sleep(1.5)
    spoken = " ".join(re.findall(r"relay: (.*)", log))
    steps = re.findall(r"\[(completed|failed|pending|cancelled)\] (.*?) —", log)
    results = [check(c, spoken) for c in scenario["checks"]]
    passed = finished and all(ok for ok, _ in results)
    return {"id": scenario["id"], "say": scenario["say"], "pass": passed, "finished": finished, "seconds": took,
            "steps": len(steps), "failed_steps": sum(1 for s in steps if s[0] == "failed"),
            "asked": re.findall(r"ASKED (.*?) ->", log), "spoken": spoken[:400],
            "checks": [d for _, d in results], "trace": [f"{o}: {d}" for o, d in steps][:40]}


def main() -> None:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", help="range like 1-10 or list 3,7")
    ap.add_argument("--out", default=str(Path(__file__).parent / "results.jsonl"))
    ap.add_argument("--url", default="http://127.0.0.1:31415/v1")
    ap.add_argument("--provider", default="freellmapi")
    ap.add_argument("--model", default="auto:smart")
    ap.add_argument("--timeout", type=int, default=240)
    ap.add_argument("--no-seed", action="store_true")
    ap.add_argument("--mode", default="normal", choices=["normal", "accessibility"])
    a = ap.parse_args()

    chosen = SCENARIOS
    if a.only:
        ids: set[int] = set()
        for part in a.only.split(","):
            lo, _, hi = part.partition("-")
            ids |= set(range(int(lo), int(hi or lo) + 1))
        chosen = [s for s in SCENARIOS if s["id"] in ids]

    configure(a.url, a.provider, a.model, a.mode)
    if not a.no_seed:
        seed()
    out = Path(a.out)
    passed = 0
    with out.open("a", encoding="utf-8") as f:
        for s in chosen:
            r = run(s, a.timeout)
            passed += r["pass"]
            f.write(json.dumps(r, ensure_ascii=False) + "\n")
            f.flush()
            print(f"{'PASS' if r['pass'] else 'FAIL'} #{r['id']:>3} {r['seconds']:>6}s steps={r['steps']:<2} {r['say'][:60]!r} {r['checks']}", flush=True)
    print(f"\n{passed}/{len(chosen)} passed")


if __name__ == "__main__":
    main()
