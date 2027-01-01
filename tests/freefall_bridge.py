"""Run with the validated Freefall Python image. Never start Codex or a desktop client."""
import ast
import asyncio
from contextlib import redirect_stdout, redirect_stderr
from io import StringIO
import os
from pathlib import Path
import re
import runpy
import tempfile
from types import SimpleNamespace as NS
from unittest.mock import AsyncMock, Mock, patch

from freefall import __version__
from freefall.brain import RunResult
from freefall.clock import SessionClock
from freefall.commands import parse_line
from freefall.config import Config, load_config
from freefall.elements import parse_table
from freefall.providers import chatgpt, get_provider
from freefall.server import Hub, _start_windows_control
from freefall.server.dispatch import WireSink
from freefall.server.session import Session
from freefall.types import Frame


ENGINE = Path(__file__).resolve().parents[1] / "engine"
SINCE_040 = tuple(map(int, __version__.split("."))) >= (0, 4, 0)


def adapter(work):
    # Only load the functions under test. Importing the executable entry point
    # would check the Windows Store account and launch the user's Codex.
    path = ENGINE / "ligacao.py"
    tree = ast.parse(path.read_text(encoding="utf-8"))
    functions = [node for node in ast.walk(tree) if isinstance(node, ast.FunctionDef)
                 and node.name in ("create", "watch_clicks", "observe_local_results")]
    assert len(functions) == 3
    scope = dict(cg=chatgpt, re=re, binary="fixture", args=["fixture"], work=work)
    exec(compile(ast.Module(body=functions, type_ignores=[]), str(path), "exec"), scope)
    return NS(create=scope["create"], watch_clicks=scope["watch_clicks"],
              observe_local_results=scope["observe_local_results"])


def check_startup():
    # Parse the adapter's command without starting the Store binary or a real server.
    from freefall import cli
    source = (ENGINE / "ligacao.py").read_text(encoding="utf-8")
    argv, = (call.args[0] for call in ast.walk(ast.parse(source)) if isinstance(call, ast.Call)
             and isinstance(call.func, ast.Attribute) and call.func.attr == "main"
             and isinstance(call.func.value, ast.Name) and call.func.value.id == "cli")
    # Only the config path and the port are variable.
    args = [ast.literal_eval(arg) if isinstance(arg, ast.Constant) else None for arg in argv.elts]
    for flag, value in (("--config", str(ENGINE / "voz.toml")), ("--port", "8765")):
        index = args.index(flag) + 1
        assert args[index] is None
        args[index] = value
    assert None not in args
    parsed = cli.build_parser().parse_args(args)
    assert parsed.only_named_hosted
    output = StringIO()
    marker = "brain listening on ws://127.0.0.1:8765/v1/session (provider=chatgpt:"

    async def bind(host, port, cfg, on_listening, allow_remote):
        assert (host, port) == ("127.0.0.1", 8765) and not allow_remote
        assert cfg.provider == "chatgpt:" and not cfg.codex_effort and cfg.decider == "local"
        assert cfg.stt == "off" and cfg.confirmations and not cfg.drive_allowed and not cfg.log_sessions
        assert marker not in output.getvalue()
        on_listening()

    with redirect_stdout(output), redirect_stderr(output), patch("freefall.typed_text.scrub_console"), \
            patch("freefall.server.serve", bind), \
            patch.object(cli, "run_until_terminated", lambda start: asyncio.run(start())):
        assert not parsed.func(parsed)
    assert output.getvalue().count(marker) == 1
    print(f"PASS Freefall {__version__} loopback-only startup and readiness after simulated bind")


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
        # A command split over two deltas, then a new message in the same turn.
        parts = [("1", "say "), ("1", "Pronto")]
        if SINCE_040:
            parts.append(("2", "done"))
        for item, text in parts:
            self.queue.put_nowait({"method": "item/agentMessage/delta", "params": {"itemId": item, "delta": text}})
        self.queue.put_nowait({"method": "turn/completed", "params": {"turn": {"status": "completed"}}})
        return {"turn": {"id": "fixture-turn"}}


async def check_provider(bridge):
    cfg = load_config(ENGINE / "voz.toml")
    assert cfg.provider == "chatgpt:" and not cfg.codex_effort
    assert cfg.confirmations and not cfg.log_sessions and not cfg.drive_allowed
    assert cfg.max_turns == 8 and getattr(cfg, "gate_profile", "main") == "main"
    assert getattr(cfg, "planner_tools", "off") == "off" and not getattr(cfg, "escalate_model", "")
    assert cfg.decider == "local" and cfg.stt == "off" and cfg.stt_language == "pt"
    if SINCE_040:
        from freefall.config import read_back_flags
        assert read_back_flags(cfg, "windows") == (False, False)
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
            expected = ["say Pronto", "done"] if SINCE_040 else ["say Pronto"]
            assert "".join(result).splitlines() == expected
            thread, turn = transport.calls["thread/start"], transport.calls["turn/start"]
            assert thread["sandbox"] == "read-only" and thread["ephemeral"]
            if provider is override:
                assert thread["model"] == "fixture-model" and turn["effort"] == "high"
            else:
                assert {"model", "effort"}.isdisjoint(thread.keys() | turn.keys())
    print("PASS Codex defaults for voice and planning, explicit control and privacy flags")


async def check_stream_recovery(bridge):
    # A retry can repeat a delivered tool call. Only the ID, not the text,
    # determines whether a call was already delivered.
    class Replay(Transport):
        def __init__(self, fail):
            super().__init__()
            self.fail = fail
            self.responses = []

        async def reply(self, msg, result):
            assert result["success"]
            self.responses.append(msg["id"])

        async def request(self, method, params):
            if method == "thread/start":
                return await super().request(method, params)
            assert method == "turn/start"
            if self.fail:
                self.queue.put_nowait({"method": "item/agentMessage/delta", "params": {"delta": "done"}})
                turn = {"status": "failed", "error": {"message": "synthetic stream failure"}}
            else:
                for index, call_id in enumerate(("a", "a", "b"), 1):
                    if index == 2:
                        self.queue.put_nowait({"method": "error", "params": {"willRetry": True}})
                    self.queue.put_nowait({
                        "id": index, "method": "item/tool/call",
                        "params": {"tool": chatgpt.TOOL_NAME, "callId": call_id, "arguments": {"lines": ["press tab"]}},
                    })
                turn = {"status": "completed"}
            self.queue.put_nowait({"method": "turn/completed", "params": {"turn": turn}})
            return {"turn": {"id": "fixture-turn"}}

    for fail in (True, False):
        provider = bridge.create("", None)
        transport = Replay(fail)
        lines = []
        with patch.object(provider, "_client", AsyncMock(return_value=transport)):
            try:
                async for piece in provider.stream([chatgpt.Message("user", "teste")]):
                    lines.append(str(piece))
            except chatgpt.ProviderError as exc:
                assert fail and "synthetic stream failure" in str(exc) and not lines
            else:
                assert not fail and lines == ["press tab\n", "press tab\n"], lines
                assert transport.responses == [1, 2, 3]
    print("PASS Codex failed stream, retry, duplicate delivery and separate identical commands")


async def check_clicks(bridge, targets, click, *, count=3, by_element=False, lose_last=True):
    assert count > 0 and len(targets) == count + 1
    session = NS(clock=SessionClock(), owner=True, local=False, mode="background",
                 id="s_" + "a" * 32, tasks={}, acted=[], action_times=[])
    session.validate_mode = lambda mode: None
    session.frame_hold = lambda frame: None
    received = []

    async def label(text):
        await asyncio.sleep(0)

    async def request(cmd_id, event, timeout, cmds):
        assert event == "computer.commands" and len(cmds) == 1
        if by_element:
            assert cmds[0]["element"] == {"table": f"buttons{session.current}", "n": 1}
        pos = cmds[0]["target"]
        received.append((pos["x"], pos["y"]))
        await click(*received[-1])
        # Exercise both a lost final acknowledgement and a complete sequence.
        if not lose_last or session.current != count:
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
            point = parse_line(f"click {x} {y}")
            cmd = point
            if by_element:
                element = dict(n=1, role="button", title="Teste", x=x-2, y=y-2, w=4, h=4)
                table = parse_table(dict(table=f"buttons{i}", frame_seq=i, frame=[800, 600], elements=[element]))
                cmd = parse_line("press #1", elements=table)
                assert cmd.verb == "el_press"
            if i == count + 1:
                sink.stopping = lambda: True
                assert (await sink.execute(cmd, frame)).error
                break
            first, duplicate = await asyncio.gather(sink.execute(cmd, frame), sink.execute(cmd, frame))
            missing = lose_last and i == count
            assert duplicate.error and bool(first.error) == missing
            if __version__ == "0.6.0":
                delivered = getattr(session, "_ffv_delivered", None)
                assert (delivered == (i, session.cmd_id)) == (not missing)
            assert (await sink.execute(cmd, frame)).error
            if by_element:
                # Losing an element acknowledgement must not cause a second coordinate click.
                assert (await sink.execute(point, frame)).error
    assert received == targets[:count] and len(session.acted) == count - int(lose_last)
    scenario = "lost acknowledgement" if lose_last else "all acknowledged"
    print("PASS", count, "consecutive requests, concurrent repeats,", scenario, "and stop")


async def check_control(work):
    # Use the release's authenticated loopback protocol with a synthetic session.
    # No process enumeration, account, capture backend or desktop input.
    cfg = Config(provider="fake:demo", log_sessions=False)
    hub = Hub(cfg)
    session = Session(cfg, ws=NS(), task_ids=hub.task_ids)
    session.emit = AsyncMock()
    hub.sessions.add(session)
    endpoint = Path(work) / "control.json"
    with patch.dict(os.environ, SystemRoot=os.environ.get("SystemRoot", work)):
        server = runpy.run_path(str(ENGINE / "servidor.py"))
    with patch.dict(os.environ, LOCALAPPDATA=work):
        kind = server["_command_kind"]
        voice = Path(work) / "FreefallVoz" / "ligacao.py"
        assert kind(f'"Python folder/python.exe" -I -B -u "{voice}" 9876', 9876) == "voz"
        assert kind(f'python.exe -I -B "{ENGINE / "ligacao.py"}" 9999', 9999) == "voz"
        assert kind(f'python.exe other.py "{voice}" 9876', 9876) is None
        assert kind("python.exe -m freefall.cli serve", 8765) == "freefall"
        assert kind("python.exe -m freefall.cli serve --port=9416", 9416) == "freefall"
        assert kind("python.exe -m freefall.cli serve --port 9416", 8765) is None
        assert kind("python.exe -m freefall.cli serve --port 9416 --port 9417", 9416) is None
        assert kind("python.exe other.py -m freefall.cli serve", 8765) is None
    bridge = server["PrivateBridge"]()

    async def finish(_):
        return RunResult("done", summary="teste", turns=1)

    try:
        async with await _start_windows_control(hub, endpoint) as control:
            port = control.server.sockets[0].getsockname()[1]
            row = dict(kind="freefall", port=8765, control=port, pid=41)
            with patch.dict(bridge.call.__globals__, active=lambda: row, socket_path=lambda p: endpoint):
                assert (await server["freefall_status"]())["connected"]
                assert await bridge.call("tasks") == []
                # The bridge refuses a changed endpoint before it issues a command.
                other = dict(row, control=port % 65535 + 1)
                with patch.dict(bridge.call.__globals__, active=lambda: other):
                    try:
                        await bridge.call("tasks")
                    except ValueError as exc:
                        assert "sessão mudou" in str(exc)
                    else:
                        raise AssertionError("Accepted a changed endpoint")
                # Even a different process reusing the exact same port must receive nothing.
                writer = NS(get_extra_info=lambda key: ("127.0.0.1", port), write=Mock(),
                            close=Mock(), wait_closed=AsyncMock())
                answers = iter((row, dict(row, pid=42)))
                with patch.dict(bridge.call.__globals__, active=lambda: next(answers)), \
                        patch.object(bridge, "_open_windows", AsyncMock(return_value=(None, writer, "fixture"))):
                    try:
                        await bridge.call("tasks")
                    except ValueError as exc:
                        assert "sessão mudou" in str(exc)
                    else:
                        raise AssertionError("Accepted a different owner")
                    writer.write.assert_not_called()
                    writer.close.assert_called_once()
                print("PASS Windows command identity and refusal before sending to a changed owner")
                assert await bridge.call("set_mode", mode="dry-run") == {"mode": "dry-run"}
                first = session.tasks.add("Primeiro pedido", activate=True)
                session.current = first.id
                assert (await bridge.call("task_status", id=first.id))["state"] == "active"
                assert (await bridge.call("stop"))["stopped"]
                assert (await bridge.call("task_status", id=first.id))["outcome"] == "stopped"
                assert session.fresh_after is not None

                session.ring.push(Frame(b"fixture", 80, 60, session.clock.now()))
                second = session.tasks.add("Novo pedido", activate=True)
                session.current = second.id
                brain = NS(run=finish, cfg=NS(guide=False), said=[])
                await session.plan(brain, second)
                assert first.id != second.id
                assert (await bridge.call("task_status", id=second.id))["outcome"] == "completed"
                assert (await bridge.call("task_status", id=first.id))["outcome"] == "stopped"
    finally:
        await bridge.close()
        await session.close()
    print("PASS private Freefall control, stop, fresh frame and independent task outcomes")


async def main():
    async def record_only(x, y):
        pass

    with tempfile.TemporaryDirectory() as work:
        bridge = adapter(work)
        await check_provider(bridge)
        if __version__ == "0.6.0":
            await check_stream_recovery(bridge)
        await check_control(work)
        targets = [(90, 60), (220, 60), (350, 60), (90, 60)]
        await check_clicks(bridge, targets, record_only)
        if SINCE_040:
            await check_clicks(bridge, targets, record_only, by_element=True)


if __name__ == "__main__":
    if SINCE_040:
        check_startup()
    asyncio.run(main())
