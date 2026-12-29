"""Exercise installed hooks with a local simulated response. Supply Codex and target HWNDs."""
import ctypes
import json
import os
import pathlib
import shutil
import subprocess
import sys
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

origin, target = map(int, sys.argv[1:3])
short = "--short" in sys.argv
root = pathlib.Path(os.environ["LOCALAPPDATA"]) / "CodexDistractor"
settings = (root / "settings.json").read_bytes()
prefs = json.loads(settings)
assert prefs["Phone"] == "Off" and prefs["Enabled"] and prefs["Desktop"] == "Abrupt"
u = ctypes.windll.user32
assert u.IsWindow(origin) and u.IsWindow(target)
assert u.GetForegroundWindow() == origin, "Start with Codex in front"
start = time.monotonic()
mock_finished = threading.Event()
def log(*args):
    print(f"{time.monotonic()-start:5.2f}", *args, flush=True)

class Mock(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass
    def do_POST(self):
        self.rfile.read(int(self.headers.get("Content-Length", 0)))
        if not self.path.endswith("/responses"):
            self.send_error(404)
            return
        log("Local mock received request")
        self.send_response(200)
        self.send_header("Content-Type", "text/event-stream")
        self.end_headers()
        def event(name, **body):
            data = json.dumps({"type": name, **body})
            self.wfile.write(f"event: {name}\ndata: {data}\n\n".encode())
            self.wfile.flush()
        event("response.created", response={"id":"resp_test","status":"in_progress"})
        time.sleep(0.2 if short else prefs["Delay"]+2)
        item = {"type":"message","role":"assistant","id":"msg_test","phase":"final_answer",
                "content":[{"type":"output_text","text":"Window switch test complete."}]}
        event("response.output_item.done", output_index=0, item=item)
        mock_finished.set()
        event("response.completed", response={"id":"resp_test","status":"completed","output":[item]})
        log("Local mock finished")

with ThreadingHTTPServer(("127.0.0.1", 0), Mock) as server:
    threading.Thread(target=server.serve_forever,daemon=True).start()
    endpoint = f"http://127.0.0.1:{server.server_port}/v1"
    cmd = [shutil.which("codex"), "--no-daemon","exec","--ephemeral","--json",
           "-c",'model_provider="switch_test"',
           "-c",f'model_providers.switch_test={{name="Local switch test",base_url="{endpoint}",wire_api="responses",request_max_retries=0,stream_max_retries=0}}',
           "Local window switch integration test"]
    proc = subprocess.Popen(cmd,stdout=subprocess.PIPE,stderr=subprocess.PIPE,creationflags=subprocess.CREATE_NO_WINDOW)
    result = []
    threading.Thread(target=lambda:result.append(proc.communicate()),daemon=True).start()
    seen = []
    returned_after_completion = False
    last = None
    completed = None
    while time.monotonic()-start < prefs["Delay"]+25:
        active = u.GetForegroundWindow()
        if not seen or seen[-1]!=active:
            if active == origin and target in seen and mock_finished.is_set():
                returned_after_completion = True
            seen.append(active)
            log("foreground", "Codex" if active==origin else "target" if active==target else active)
        if (root/"activity.json").exists():
            state = (root/"activity.json").read_text(encoding="utf-8-sig").strip()
            if last != state:
                log(state)
                last = state
        if result:
            if not completed:
                completed = time.monotonic()
            if time.monotonic()-completed > 2:
                break
        time.sleep(.05)
    if not result:
        proc.terminate()
        raise RuntimeError("CLI timeout")
    server.shutdown()
    out,err = result[0]
    log("Codex exit",proc.returncode)
    for line in out.splitlines():
        try:
            event = json.loads(line)
            log(event.get("type"),event.get("item",{}).get("type",""))
        except ValueError:
            pass
    if proc.returncode or b"Window switch test complete." not in out:
        print(err.decode(errors="replace")[-700:])
        print(out.decode(errors="replace")[-500:])
        sys.exit(1)
    assert settings == (root/"settings.json").read_bytes()
    assert short or returned_after_completion, "Return to Codex was not observed after the mock completed"
    assert seen[-1] == origin and (target in seen) != short and "Prompt finished" in (last or "")
    log("PASS", "short prompt stayed in Codex" if short else "full round trip")

