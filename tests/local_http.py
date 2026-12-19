"""Local Streamable HTTP checks with simulated providers. No live desktop tools."""
from contextlib import contextmanager
import http.client
import json
import os
from pathlib import Path
import secrets
import subprocess
import sys
import tempfile
import time


def test(command):
    token = secrets.token_hex(32)
    auth = "Bearer " + token
    env = dict(os.environ, OMNI_NODE=sys.executable, OMNI_FREEFALL_PYTHON=sys.executable,
               OMNI_MCP_TOKEN=token, OMNI_HTTP_TOOLS="")

    def send(method="tools/list", params=None, status=200, path="/mcp", headers=None, verb="POST", ident=1):
        conn = http.client.HTTPConnection("127.0.0.1", 47391, timeout=30)
        try:
            rpc = {"jsonrpc": "2.0", "method": method, "params": params or {}}
            if ident is not None:
                rpc["id"] = ident
            hdr = {"Authorization": auth, "Content-Type": "application/json"}
            hdr.update(headers or {})
            conn.request(verb, path, body=json.dumps(rpc), headers=hdr)
            res = conn.getresponse()
            body = res.read()
            assert res.status == status, (res.status, body[:100])
            assert res.getheader("Access-Control-Allow-Origin") is None
            if res.status == 200:
                data = json.loads(body)
                assert data["id"] == ident
                return data
        finally:
            conn.close()

    @contextmanager
    def server(tools):
        env["OMNI_HTTP_TOOLS"] = tools
        with subprocess.Popen(command + ["--http"], env=env) as proc:
            try:
                for _ in range(100):
                    assert proc.poll() is None, proc.returncode
                    try:
                        # Never send credentials until this process has bound the endpoint.
                        send(status=401, headers={"Authorization": "Bearer invalid"})
                        break
                    except ConnectionRefusedError:
                        time.sleep(0.05)
                else:
                    raise RuntimeError("Server startup timeout")
                time.sleep(0.1)
                assert proc.poll() is None, proc.returncode
                yield
            finally:
                if proc.poll() is None:
                    proc.terminate()
                    proc.wait(5)

    for kw in [{"OMNI_MCP_TOKEN": "short"}, {"OMNI_HTTP_TOOLS": "*"}]:
        bad = subprocess.run(command + ["--http"], env=dict(env, **kw), timeout=5)
        assert bad.returncode == 2

    with tempfile.TemporaryDirectory() as root:
        for tag in ("freefall", "commander"):
            path = Path(root, tag + ".py")
            path.write_bytes(b'\n' + Path(__file__).with_name("gateway.py").read_bytes().replace(
                b'def mock():', b'def mock():\n    assert "OMNI_MCP_TOKEN" not in os.environ'))
            env["OMNI_" + tag.upper() + "_SERVER"] = str(path)
        with server(""):
            send(verb="GET", status=405)
            send(headers={"Authorization": auth[:-1] + "z"}, status=401)
            send(headers={"Origin": "https://example.com"}, status=403)
            send(headers={"MCP-Protocol-Version": "invalid"}, status=400)
            send(headers={"Content-Type": "text/plain"}, status=415)
            send(path="/mcp?x=1", status=404)
            send(headers={"Content-Length": "1048577"}, status=413)
            data = send("initialize", {"protocolVersion": "2025-06-18"})
            assert data["result"]["protocolVersion"] == "2025-06-18"
            send("notifications/initialized", ident=None, status=202)
            assert [x["name"] for x in send()["result"]["tools"]] == ["omni_status"]
            assert "content" in send("tools/call", {"name": "omni_status"})["result"]
            assert "error" in send("tools/call", {"name": "commander_second"})
        with server("commander_second"):
            assert [x["name"] for x in send()["result"]["tools"]] == ["omni_status", "commander_second"]
            args = {"text": "ação 👍"}
            data = send("tools/call", {"name": "commander_second", "arguments": args}, ident="req-id")
            assert data["result"]["structuredContent"] == args
            assert "error" in send("tools/call", {"name": "commander_first"})
    print("PASS local HTTP, authentication, origin, methods, size, allowlist and isolation")


if __name__ == "__main__":
    test(sys.argv[1:])
