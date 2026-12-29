"""Observe actual window focus during a real, read-only Codex CLI prompt."""
import ctypes
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import threading
import time

origin, target = map(int, sys.argv[1:3])
state = Path(os.environ["LOCALAPPDATA"]) / "CodexDistractor"
settings = (state / "settings.json").read_bytes()
prefs = json.loads(settings)
assert prefs["Enabled"] and prefs["Desktop"] == "Abrupt" and prefs["Phone"] == "Off"
user32 = ctypes.windll.user32
assert user32.GetForegroundWindow() == origin
start = time.monotonic()
finished = threading.Event()
events = []

def log(message):
    print(f"{time.monotonic() - start:.2f}s  {message}", flush=True)

prompt = (
    "This is an authorized, read-only integration test of the Codex distraction plugin. "
    "Use the shell once to run Start-Sleep -Seconds 12, then respond with exactly "
    "REAL WINDOW SWITCH TEST COMPLETE. Do not edit any files."
)
cli = shutil.which("codex")
process = subprocess.Popen(
    [cli, "--no-daemon", "exec", "--ephemeral", "--json", "--sandbox", "read-only", prompt],
    stdout=subprocess.PIPE, stderr=subprocess.PIPE, creationflags=subprocess.CREATE_NO_WINDOW,
    text=True, encoding="utf-8", errors="replace",
)

def read_events():
    for line in process.stdout:
        try:
            event = json.loads(line)
        except ValueError:
            continue
        events.append(event)
        if event.get("type") == "turn.completed":
            finished.set()
        log(event.get("type", "event"))

reader = threading.Thread(target=read_events, daemon=True)
reader.start()
error = []
threading.Thread(target=lambda: error.append(process.stderr.read()), daemon=True).start()
seen = []
last = None
deadline = start + 180
while time.monotonic() < deadline:
    active = user32.GetForegroundWindow()
    if not seen or active != seen[-1]:
        seen.append(active)
        log("Focus: " + ("Codex" if active == origin else "Brave" if active == target else str(active)))
    if (state / "activity.json").exists():
        activity = (state / "activity.json").read_text(encoding="utf-8-sig")
        if activity != last:
            last = activity
            log(activity)
    if process.poll() is not None:
        time.sleep(.4)
        if user32.GetForegroundWindow() == origin and seen[-1] != origin:
            seen.append(origin)
            log("Focus: Codex")
        break
    time.sleep(.10)
else:
    process.terminate()
    raise RuntimeError("Real prompt timed out")
reader.join(2)
log("CLI exit " + str(process.returncode))
if process.returncode:
    print("CLI error:", "".join(error)[-1200:])
assert settings == (state / "settings.json").read_bytes()
assert finished.is_set() and process.returncode == 0
messages = [event.get("item", {}).get("text", "") for event in events
            if event.get("item", {}).get("type") == "agent_message"]
assert any(messages), "No model answer received"
log("Model answer: " + messages[-1][:300])
assert target in seen and seen[-1] == origin and "Prompt finished" in (last or "")
log("PASS: real Codex prompt switched to Brave and returned to Codex")
