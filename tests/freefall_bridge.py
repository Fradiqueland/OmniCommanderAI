"""Run with the validated Freefall Python image. Never start Codex or a desktop client."""
import ast
import asyncio
from pathlib import Path
import re
import tempfile
from types import SimpleNamespace as NS
from unittest.mock import patch

from freefall.clock import SessionClock
from freefall.commands import parse_line
from freefall.config import load_config
from freefall.providers import chatgpt, get_provider
from freefall.server.dispatch import WireSink


ENGINE = Path(__file__).resolve().parents[1] / "engine"


def adapter(work):
    # Only load the functions under test. Importing the executable entry point
    # would check the Windows Store account and launch the user's Codex.
    path = ENGINE / "ligacao.py"
    tree = ast.parse(path.read_text(encoding="utf-8"))
    functions = [node for node in ast.walk(tree) if isinstance(node, ast.FunctionDef)
                 and node.name in ("create", "watch_clicks")]
    assert len(functions) == 2
    scope = dict(cg=chatgpt, re=re, binary="fixture", args=["fixture"], work=work)
    exec(compile(ast.Module(body=functions, type_ignores=[]), str(path), "exec"), scope)
    return NS(create=scope["create"], watch_clicks=scope["watch_clicks"])


class Transport:
    """Record the provider's actual JSON-RPC parameters without using an account."""
    closed = False

    def __init__(self):
        self.calls = {}
        self.queue = asyncio.Queue()

    def subscribe(self, thread):
        assert thread == "fixture"
        return self.queue

    def unsubscribe(self, thread):
        assert thread == "fixture"

    async def request(self, method, params):
        self.calls[method] = params
        if method == "thread/start":
            return {"thread": {"id": "fixture"}}
        assert method == "turn/start" and params["threadId"] == "fixture"
        self.queue.put_nowait({"method": "item/agentMessage/delta", "params": {"delta": "ok"}})
        self.queue.put_nowait({"method": "turn/completed", "params": {"turn": {"status": "completed"}}})
        return {"turn": {"id": "fixture-turn"}}


async def check_provider(bridge):
    cfg = load_config(ENGINE / "voz.toml")
    assert cfg.provider == "chatgpt:" and not cfg.codex_effort
    assert cfg.confirmations and not cfg.log_sessions and not cfg.drive_allowed
    with patch.object(chatgpt, "create", bridge.create):
        voice = get_provider(cfg.provider, cfg)
        plan = bridge.create("", None)
        override = bridge.create("fixture-model", NS(codex_effort="high"))
        for provider in (voice, plan, override):
            transport = Transport()

            async def client():
                return transport

            with patch.object(provider, "_client", client):
                result = [item async for item in provider.stream([chatgpt.Message("user", "teste")])]
            assert "".join(result).strip() == "ok"
            thread, turn = transport.calls["thread/start"], transport.calls["turn/start"]
            assert thread["sandbox"] == "read-only" and thread["ephemeral"]
            if provider is override:
                assert thread["model"] == "fixture-model" and turn["effort"] == "high"
            else:
                assert {"model", "effort"}.isdisjoint(thread.keys() | turn.keys())
    print("PASS Codex defaults for voice and planning, explicit control and privacy flags")


async def check_clicks(bridge, targets, click):
    session = NS(clock=SessionClock(), owner=True, local=False, mode="background",
                 id="s_" + "a" * 32, tasks={}, acted=[], action_times=[])
    session.validate_mode = lambda mode: None
    session.frame_hold = lambda frame: None
    received = []

    async def label(text):
        await asyncio.sleep(0)

    async def request(cmd_id, event, timeout, cmds):
        assert event == "computer.commands" and len(cmds) == 1
        pos = cmds[0]["target"]
        received.append((pos["x"], pos["y"]))
        await click(*received[-1])
        # Lose the acknowledgement after the third click has been delivered.
        if session.current != 3:
            return {"ok": True, "at": session.clock.now()}

    session.label, session.request = label, request
    with patch.object(WireSink, "execute", WireSink.execute):
        bridge.watch_clicks()
        sink = WireSink(session)
        for i, (x, y) in enumerate(targets, 1):
            session.current, session.cmd_id = i, f"c_{i:012d}"
            session.tasks[i] = NS(title="Pedido de voz no Brave. Um só clique. Teste")
            frame = NS(seq=i, t=session.clock.now(), meta={"display": 0})
            session.ring = NS(newest=lambda: frame)
            for denied in (f"double {x} {y}", f"click {x} {y} x2", 'type "texto"'):
                assert (await sink.execute(parse_line(denied), frame)).error
            cmd = parse_line(f"click {x} {y}")
            if i == 4:
                sink.stopping = lambda: True
                assert (await sink.execute(cmd, frame)).error
                break
            first, duplicate = await asyncio.gather(sink.execute(cmd, frame), sink.execute(cmd, frame))
            assert duplicate.error and bool(first.error) == (i == 3)
            assert (await sink.execute(cmd, frame)).error
    assert received == targets[:3] and len(session.acted) == 2
    print("PASS three consecutive requests, concurrent repeats, lost acknowledgement and stop")


async def main():
    async def record_only(x, y):
        pass

    with tempfile.TemporaryDirectory() as work:
        bridge = adapter(work)
        await check_provider(bridge)
        await check_clicks(bridge, [(90, 60), (220, 60), (350, 60), (90, 60)], record_only)


if __name__ == "__main__":
    asyncio.run(main())
