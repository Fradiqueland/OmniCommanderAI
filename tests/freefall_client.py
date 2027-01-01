"""Check the real Windows CLI wire format with Freefall's built-in fake backends."""
import asyncio
from contextlib import redirect_stdout
from io import StringIO
import os
from pathlib import Path
import re
import runpy
import secrets
import sys
import tempfile
from unittest.mock import patch

from websockets.asyncio.server import serve
from freefall import __version__
from freefall.config import Config
from freefall.server import Hub


async def exercise(work):
    client = Path(sys.executable).resolve().parents[2] / "bin/freefall-windows.exe"
    script = work / "script.txt"
    script.write_text('click 300 200\ndone "Pronto."\n', encoding="utf-8")
    adapter = runpy.run_path(str(Path(__file__).with_name("freefall_bridge.py")))["adapter"](work)
    adapter.watch_clicks()
    adapter.observe_local_results()
    token = secrets.token_hex(32)
    cfg = Config(provider="fake:scripted", decider="local", stt="off", max_turns=1, max_seconds=15,
                 drive_allowed=False, log_sessions=False, data_dir=str(work))
    hub = Hub(cfg, owner_token=token)
    task = "Pedido de voz no Brave. Um só clique. Clica no botão azul."
    system = ("SystemRoot", "WINDIR", "TEMP", "TMP", "PATH", "ComSpec", "PATHEXT")
    env = {key: os.environ[key] for key in system if key in os.environ}
    env.update(HOME=str(work), USERPROFILE=str(work), LOCALAPPDATA=str(work), APPDATA=str(work),
               FREEFALL_FAKE_SCRIPT_FILE=str(script))
    with patch.dict(os.environ, env, clear=True), redirect_stdout(StringIO()) as trace:
        async with serve(hub.websocket, "127.0.0.1", 0, max_size=8 << 20, origins=[None]) as service:
            url = f"ws://127.0.0.1:{service.sockets[0].getsockname()[1]}/v1/session"
            # --fake is unconditional. No OS capture, app launch or desktop input.
            proc = await asyncio.create_subprocess_exec(
                str(client), "--fake", "--brain", url, "--private", "FixtureApp",
                "--mode", "background", "--seconds", "20", "--text", task, cwd=work,
                env=dict(env, FREEFALL_OWNER_TOKEN=token, FREEFALL_OWNER_BRAIN=url),
                stdout=asyncio.subprocess.PIPE, stderr=asyncio.subprocess.PIPE)
            try:
                out, err = await asyncio.wait_for(proc.communicate(), 30)
            finally:
                if proc.returncode is None:
                    proc.kill()
                    await proc.wait()
                await hub.stop_sessions()
    lines = out.decode("utf-8").splitlines()
    sessions = [m[1] for line in lines if (m := re.fullmatch(r"session (s_[0-9a-f]{32}) with freefall/0\.6\.0", line))]
    replies = [m[1] for line in lines if (m := re.fullmatch(r"(c_[0-9]{12}) ok=true[ \t]*", line))]
    reasons = [m[1] for line in lines if (m := re.match(r"log: brain error ([a-z_]+):", line))]
    print("Windows fixture", proc.returncode, len(sessions), len(replies), reasons)
    assert len(sessions) == 1 and replies and not any("ok=false" in line for line in lines)
    signals = trace.getvalue().splitlines()
    assert signals.count("FFV_SINGLE " + sessions[0]) == 1
    assert proc.returncode == 1 and err.decode("utf-8").strip() == "error: task stopped"
    # The stock fixture always shows the same screen. A no-effect verdict
    # must never generate a delivery-only notification to resume speech.
    assert reasons in (["no_effect"], ["unverified"])
    delivery = [line for line in signals if line.startswith("FFV_DELIVERY_ONLY ")]
    if reasons == ["no_effect"]:
        assert not delivery
    elif delivery:
        assert delivery == [f"FFV_DELIVERY_ONLY {sessions[0]} {replies[0]}"]
    print("PASS Windows Freefall --fake, private status, one delivery and unconfirmed result")


if __name__ == "__main__":
    if (sys.platform != "win32" or os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted"
            or __version__ != "0.6.0"):
        raise RuntimeError("Use the hosted Windows image test")
    with tempfile.TemporaryDirectory() as folder:
        asyncio.run(exercise(Path(folder)))
