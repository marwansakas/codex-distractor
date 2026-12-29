"""Read-only inspection of plugin hooks through Codex's app server protocol."""
import json
import os
import subprocess
import shutil

p = subprocess.Popen([shutil.which("codex"), "app-server"], stdin=subprocess.PIPE,
                     stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, text=True, encoding="utf8")

def request(method, params, index):
    msg = {"method": method, "params": params}
    if index:
        msg["id"] = index
    p.stdin.write(json.dumps(msg) + "\n")
    p.stdin.flush()
    if index:
        for line in p.stdout:
            data = json.loads(line)
            if data.get("id") == index:
                if "error" in data:
                    raise RuntimeError(data["error"])
                return data["result"]
        raise RuntimeError("Codex app-server closed")

try:
    request("initialize", {"clientInfo":{"name":"distractor-check","version":"1"},
                           "capabilities":{"experimentalApi":True}}, 1)
    request("initialized", {}, None)
    result = request("hooks/list", {"cwds":[os.getcwd()]}, 2)["data"][0]
    for issue in result["errors"] + result["warnings"]:
        if "distractor-local" in str(issue):
            print(issue)
    hooks = [h for h in result["hooks"] if "codex-distractor@" in (h.get("pluginId") or "")]
    for h in hooks:
        print(h["eventName"], h["trustStatus"], "enabled" if h["enabled"] else "disabled")
    assert len(hooks) == 4, f"Expected 4 plugin hooks, got {len(hooks)}"
finally:
    p.stdin.close()
    try:
        p.wait(3)
    except subprocess.TimeoutExpired:
        p.terminate()
