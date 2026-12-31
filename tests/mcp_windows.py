"""Exercise the installed Windows gateway in a disposable Actions job."""
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile


def exercise(node):
    temp = Path(os.environ["LOCALAPPDATA"]).resolve()
    if (sys.platform != "win32" or os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted"
            or temp.parent != Path(tempfile.gettempdir()).resolve() or not temp.name.startswith("omni-all-")):
        raise RuntimeError("Use full_modules with a clean hosted Windows runner")
    # Desktop Commander checks Chrome on startup. Do not request a browser
    # download for this test, and never launch the installed browser.
    if not any((Path(os.environ[k]) / "Google/Chrome/Application/chrome.exe").is_file()
               for k in ("ProgramFiles", "ProgramW6432", "ProgramFiles(x86)") if k in os.environ):
        raise RuntimeError("Expected the hosted runner's preinstalled Chrome")
    root = temp / "OmniCommanderAI"
    exe = root / "app/OmniCommanderAI.exe"
    python = root / "runtime-freefall/Freefall/brain/python/python.exe"
    commander = root / "modules/node_modules/@wonderwhy-er/desktop-commander/dist/index.js"
    server = Path(__file__).resolve().parents[1] / "engine/servidor.py"
    profile = temp / "profile"
    area = profile / "fixture"
    area.mkdir(parents=True)
    config = profile / ".claude-server-commander/config.json"
    config.parent.mkdir()
    settings = {"allowedDirectories": [str(area)], "telemetryEnabled": False, "fileReadLineLimit": 490}
    config.write_text(json.dumps(settings), encoding="utf-8")
    outside = profile / "outside.txt"
    outside.write_text("outside-synthetic-marker", encoding="utf-8")
    # Only test paths and OS variables enter the new process.
    system = ("SystemRoot", "WINDIR", "ComSpec", "ProgramFiles", "ProgramW6432", "ProgramFiles(x86)",
              "ProgramData", "PATH", "PATHEXT", "TEMP", "TMP", "LOCALAPPDATA", "APPDATA")
    env = {key: os.environ[key] for key in system if key in os.environ}
    env.update(USERPROFILE=str(profile), HOME=str(profile), OMNI_NODE=str(node),
               OMNI_COMMANDER_SERVER=str(commander), OMNI_FREEFALL_PYTHON=str(python),
               OMNI_FREEFALL_SERVER=str(server), DESKTOP_COMMANDER_DISABLE_TELEMETRY="1")

    requests = []

    def send(method, **params):
        msg = dict(jsonrpc="2.0", method=method, params=params)
        if not method.startswith("notifications/"):
            msg["id"] = len(requests)
        requests.append(msg)

    def call(name, **args):
        send("tools/call", name=name, arguments=args)

    target = area / "ação.txt"
    send("initialize", protocolVersion="2025-11-25", capabilities={}, clientInfo={"name": "test", "version": "1"})
    send("notifications/initialized")
    send("tools/list")
    call("omni_status")
    call("freefall_status")
    call("write_file", path=str(target), content="Olá, ação!")
    call("read_file", path=str(target))
    call("read_file", path=str(outside))
    payload = "".join(json.dumps(msg, ensure_ascii=False) + "\n" for msg in requests)
    proc = subprocess.run([str(exe), "--mcp"], input=payload.encode(), env=env, cwd=profile,
                          capture_output=True, timeout=90)
    assert proc.returncode == 0, "Gateway failed"
    replies = [json.loads(line) for line in proc.stdout.decode("utf-8-sig").splitlines()]
    assert [r["id"] for r in replies] == [0, 2, 3, 4, 5, 6, 7]
    init, listing, local, status, write, read, denied = [r["result"] for r in replies]
    assert init["protocolVersion"] == "2025-11-25"
    names = {t["name"] for t in listing["tools"]}
    assert len(names) == len(listing["tools"]) == 36, "Unexpected MCP inventory"
    assert sum(n.startswith("freefall_") for n in names) == 10
    assert sum(n.startswith("omni_") for n in names) == 1

    def content(result):
        return "\n".join(item.get("text", "") for item in result["content"])

    assert not json.loads(content(local))["workspace"]
    assert not status.get("isError"), "Freefall status unavailable without a client"
    assert json.loads(content(status)) == {"mcp": "stdio", "connected": False, "client": None, "desktop_fallback": False}
    assert not write.get("isError") and not read.get("isError")
    assert "Olá, ação!" in content(read) and target.read_text(encoding="utf-8").strip() == "Olá, ação!"
    assert "outside-synthetic-marker" not in content(denied)
    assert denied.get("isError") or "allowed" in content(denied).lower()
    saved = json.loads(config.read_text(encoding="utf-8"))
    assert all(saved[key] == value for key, value in settings.items())
    print("PASS installed Windows MCP, 36 tools, no desktop fallback, Unicode, denied read and settings")


if __name__ == "__main__":
    exercise(Path(sys.argv[1]))
