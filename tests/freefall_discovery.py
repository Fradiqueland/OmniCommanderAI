"""Windows discovery with a private profile, synthetic peers and no desktop client."""
import asyncio
from contextlib import contextmanager
import json
import os
from pathlib import Path
import re
import runpy
import shutil
import socket
import subprocess
import sys
import tempfile
from unittest.mock import patch


def peer(port):
    # Only inert loopback sockets. Use the same bundled Python and command
    # line shape as the app without importing the voice or desktop adapter.
    with socket.create_server(("127.0.0.1", port)) as hub, socket.create_server(("127.0.0.1", 0)) as control:
        with socket.create_connection(hub.getsockname()) as client, hub.accept()[0] as connection:
            print(control.getsockname()[1], flush=True)
            control.settimeout(45)
            with control.accept()[0] as channel:
                channel.settimeout(5)
                message = json.loads(channel.makefile("rb").readline(4096))
                if message == {"op": "tasks", "token": "synthetic-only"}:
                    channel.sendall(b'{"value":[{"id":"fixture"}]}\n')
            sys.stdin.read()


@contextmanager
def connected(script):
    from freefall.server import socket_path

    with socket.create_server(("127.0.0.1", 0)) as unused:
        port = unused.getsockname()[1]
    endpoint = socket_path(port)
    with subprocess.Popen([sys.executable, "-I", "-B", str(script), str(port)], cwd=script.parent,
                          stdin=subprocess.PIPE, stdout=subprocess.PIPE) as proc:
        try:
            control = int(proc.stdout.readline())
            endpoint.write_text(json.dumps({"port": control, "token": "synthetic-only"}), encoding="utf-8")
            yield {"kind": "voz", "port": port, "control": control}
        finally:
            if proc.poll() is None:
                proc.terminate()
            proc.wait(timeout=5)
            endpoint.unlink(missing_ok=True)


def exercise(work):
    script = work / "FreefallVoz/ligacao.py"
    script.parent.mkdir()
    shutil.copyfile(__file__, script)
    server = Path(__file__).resolve().parents[1] / "engine/servidor.py"
    allow = ("SystemRoot", "WINDIR", "ComSpec", "ProgramFiles", "ProgramW6432", "ProgramFiles(x86)",
             "ProgramData", "PATH", "PATHEXT", "TEMP", "TMP", "RUNNER_ENVIRONMENT")
    env = {key: os.environ[key] for key in allow if key in os.environ}
    env.update(HOME=str(work), USERPROFILE=str(work), LOCALAPPDATA=str(work), APPDATA=str(work))
    # Only use disposable runner OS fields to distinguish unavailable Windows
    # services from an incomplete stdio environment. Do not print the values.
    os_keys = ("COMPUTERNAME", "PROCESSOR_ARCHITECTURE", "SYSTEMDRIVE", "OS", "NUMBER_OF_PROCESSORS",
               "ALLUSERSPROFILE", "USERDOMAIN", "USERNAME", "PUBLIC", "CommonProgramFiles")
    fields = {key: os.environ[key] for key in os_keys if key in os.environ}
    run = subprocess.run

    def diagnostics(*args, **kwargs):
        try:
            response = run(*args, **kwargs)
        except subprocess.CalledProcessError as exc:
            codes = re.findall(rb"FullyQualifiedErrorId\s*:\s*([A-Za-z0-9_.]+)", exc.stderr)
            print("Discovery failure", exc.returncode, "error types", codes[:3], flush=True)
            raise
        except subprocess.TimeoutExpired:
            from concurrent.futures import ThreadPoolExecutor

            def check(keys):
                options = dict(kwargs, timeout=10, check=False, env={
                    **kwargs["env"], **{key: fields[key] for key in keys if key in fields}})
                try:
                    return run(*args, **options).returncode
                except subprocess.TimeoutExpired:
                    return "timeout"
            groups = [os_keys[:5], os_keys[5:], os_keys, ("COMPUTERNAME",), ("USERNAME", "USERDOMAIN")]
            with ThreadPoolExecutor(max_workers=5) as pool:
                for index, result in enumerate(pool.map(check, groups)):
                    print("Discovery diagnostic", index, result, flush=True)
            raise
        if response.returncode or not response.stdout.strip().startswith(b"["):
            # Never log a command line, paths, environment variables or the control file.
            codes = re.findall(rb"FullyQualifiedErrorId\s*:\s*([A-Za-z0-9_.]+)", response.stderr)
            print("Discovery subprocess", response.returncode, "output bytes", len(response.stdout),
                  "error bytes", len(response.stderr), "error types", codes[:3], flush=True)
        return response

    with patch.dict(os.environ, env, clear=True):
        assert Path.home() == work
        app = runpy.run_path(str(server))
        bridge = app["PrivateBridge"]()
        with patch.object(subprocess, "run", diagnostics):
            assert asyncio.run(app["freefall_status"]()) == {
                "mcp": "stdio", "connected": False, "client": None, "desktop_fallback": False}
            assert not (work / ".freefall").exists()
            from freefall.server import socket_path
            stale = socket_path(65534)
            stale.write_text("{}", encoding="utf-8")
            assert app["active"]() is None
            stale.unlink()
            print("PASS Windows Freefall discovery without a client and with a stale file", flush=True)
            with connected(script) as live:
                assert app["active"]() == live
                with connected(script):
                    try:
                        app["active"]()
                    except ValueError as exc:
                        assert "várias sessões" in str(exc)
                    else:
                        raise AssertionError("Ambiguous clients must be rejected")
                assert asyncio.run(bridge.call("tasks")) == [{"id": "fixture"}]
            assert asyncio.run(bridge.call("tasks")) == []
    print("PASS Windows Freefall active client, ambiguous clients, loopback request and disconnection")


if __name__ == "__main__":
    if sys.platform != "win32" or os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted":
        raise RuntimeError("Use a clean hosted Windows image test")
    if len(sys.argv) == 2:
        peer(int(sys.argv[1]))
    else:
        with tempfile.TemporaryDirectory(prefix="omni mcp ") as folder:
            exercise(Path(folder))
