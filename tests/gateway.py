"""Integration test via pipes. Uses only Python, never a real install or desktop."""
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile


def mock():
    provider = Path(__file__).stem
    if provider == "commander":
        assert "--no-onboarding" in sys.argv
        assert os.environ["DESKTOP_COMMANDER_DISABLE_TELEMETRY"] == "1"
    print("diagnostics", file=sys.stderr, flush=True)
    for line in sys.stdin.buffer:
        obj = json.loads(line)
        if "id" not in obj:
            continue
        if obj["method"] == "initialize":
            result = {"protocolVersion": "2025-06-18", "capabilities": {"tools": {}}}
        elif obj["method"] == "tools/list":
            print('{"jsonrpc":"2.0","method":"notifications/tools/list_changed"}', flush=True)
            page = obj["params"].get("cursor")
            name = provider + ("_second" if page else "_first")
            result = {"tools": [{"name": name, "inputSchema": {"type": "object"}}]}
            if not page:
                result["nextCursor"] = "two"
        elif obj["method"] == "tools/call":
            params = obj["params"]
            assert params["name"].startswith(provider + "_")
            if params.get("arguments", {}).get("disconnect"):
                return
            result = {"content": [{"type": "text", "text": provider}],
                      "structuredContent": params["arguments"]}
        else:
            raise AssertionError(obj)
        print(json.dumps({"jsonrpc": "2.0", "id": obj["id"], "result": result}), flush=True)


def test(command):
    def rpc(method, ident=None, **params):
        item = {"jsonrpc": "2.0", "method": method, "params": params}
        if ident is not None:
            item["id"] = ident
        return json.dumps(item, ensure_ascii=False)

    def invoke(mode, *messages, expected=0):
        proc = subprocess.run(command + [mode], env=env, capture_output=True, timeout=40,
                              input=("\n".join(messages) + "\n").encode())
        assert proc.returncode == expected, (proc.returncode, proc.stderr, proc.stdout)
        return [json.loads(s) for s in proc.stdout.decode("utf-8").splitlines()]

    with tempfile.TemporaryDirectory(prefix="MCP test ") as root:
        env = dict(os.environ, OMNI_NODE=sys.executable, OMNI_FREEFALL_PYTHON=sys.executable)
        env.pop("OMNI_WORKSPACE",None)
        for tag in ("freefall", "commander"):
            path = Path(root, tag + ".py")
            path.write_bytes(Path(__file__).read_bytes())
            env["OMNI_" + tag.upper() + "_SERVER"] = str(path)
        probe, = invoke("--probe")
        assert probe["freefall"] == probe["commander"] == 2, probe
        assert probe["total"] == 5, probe
        args = {"text": "ação 👋", "items": [43, None, False]}
        responses = invoke("--mcp", "invalid json",
                           rpc("tools/list", 0),
                           rpc("initialize", 1, protocolVersion="2025-06-18"),
                           rpc("notifications/initialized"),
                           rpc("tools/list", 2),
                           rpc("tools/call", "xyz", name="commander_second", arguments=args),
                           rpc("tools/call", 4, name="freefall_first", arguments=args),
                           rpc("tools/call", 5, name="unknown"),
                           rpc("tools/call", 6, name="commander_first", arguments={"disconnect": True}),
                           rpc("tools/call", 7, name="freefall_second", arguments=args),
                           rpc("tools/call", 8, name="commander_second", arguments=args))
        assert [x["id"] for x in responses] == [None, 0, 1, 2, "xyz", 4, 5, 6, 7, 8], responses
        assert responses[0]["error"]["code"] == -32700
        assert responses[1]["error"]["code"] == -32000
        assert responses[2]["result"]["protocolVersion"] == "2025-06-18"
        assert set(t["name"] for t in responses[3]["result"]["tools"]) == set(probe["tools"])
        for idx, provider in [(4, "commander"), (5, "freefall"), (8, "freefall")]:
            result = responses[idx]["result"]
            assert result["content"][0]["text"] == provider and result["structuredContent"] == args
        assert responses[6]["error"]["code"] == -32602
        assert responses[7]["error"]["code"] == -32002
        assert responses[9]["error"]["code"] == -32001
        env["OMNI_FREEFALL_SERVER"] += ".missing"
        partial, = invoke("--probe")
        assert partial["commander"] == 2 and partial["freefall"] == 0
        env["OMNI_COMMANDER_SERVER"] += ".missing"
        empty, = invoke("--probe")
        assert empty["tools"] == ["omni_status"]
        env["OMNI_WORKSPACE"] = root
        Path(root,"sample.txt").write_text("Olá",encoding="utf-8")
        Path(root,".hidden.txt").write_text("private",encoding="utf-8")
        replies=invoke("--mcp-lite", rpc("initialize",1),
            rpc("tools/call",2,name="omni_find",arguments={"query":"sample"}),
            rpc("tools/call",3,name="omni_read_text",arguments={"name":"sample.txt"}),
            rpc("tools/call",4,name="omni_read_text",arguments={"name":"../outside.txt"}),
            rpc("tools/call",5,name="omni_read_text",arguments={"name":".hidden.txt"}),
            rpc("tools/call",6,name="omni_read_text",arguments={"name":"file:stream.txt"}))
        assert json.loads(replies[1]["result"]["content"][0]["text"])[0]["name"]=="sample.txt"
        assert replies[2]["result"]["content"][0]["text"]=="Olá"
        assert all(r["result"]["isError"] for r in replies[3:])
        print("PASS MCP routing, pagination, Unicode, isolation, partial/offline states")


if __name__ == "__main__":
    if Path(__file__).stem in {"freefall", "commander"}:
        mock()
    elif len(sys.argv) > 1:
        test(sys.argv[1:])
    else:
        sys.exit("python tests/gateway.py path/to/OmniCommanderAI.exe")
