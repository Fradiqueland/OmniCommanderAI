"""Exercise a delayed page using only synthetic frames and an in-memory sink."""
import asyncio
from contextlib import redirect_stdout, suppress
from io import StringIO
from pathlib import Path
import runpy
from types import SimpleNamespace
from unittest.mock import patch

from freefall import __version__
from freefall.act.executor import ExecResult, Executor
from freefall.act.quartz import DryRunBackend
from freefall.brain import Brain, BrainConfig
from freefall.capture.ring import FrameRing
from freefall.clock import SessionClock
from freefall.decide.local import LocalDecider
from freefall.elements import ElementStore, parse_table
from freefall.providers.fake import FakeProvider
from freefall.safety.gate import SafetyGate
from freefall.safety.killswitch import KillSwitch
from freefall.types import DisplayGeometry, Frame


def address_bar(url):
    return dict(n=1, role="field", title="Barra de endereço e pesquisa", value=url,
                id="web_browser_address_and_search_field", x=20, y=5, w=600, h=30)


async def check_planner(task, start, url, code, *, owner=True, receipt=None, stopping=False):
    # Run the real offline checker on synthetic Windows frames. Only the
    # recording executor sees the action. Never let a missing verdict turn
    # into success, a second action or a log containing the URL.
    clock, killswitch = SessionClock(), KillSwitch()
    frames, tables = FrameRing(), ElementStore()
    display = DisplayGeometry(0, 0, 0, 800, 600, 1)
    sent = []

    def draw(value, initial):
        frame = frames.push(Frame(b"\xff\xd8" + value.encode(), 800, 600, clock.now(), display=display))
        frame.changed = True
        rows = [address_bar(value)]
        if initial:
            rows.append(dict(n=2, role="button", title="Guia", x=50, y=100, w=120, h=48))
        tables.put(parse_table(dict(table=f"t{frame.seq}", frame_seq=frame.seq, frame=[800, 600], elements=rows)))

    class Recorder(Executor):
        async def execute(self, cmd, frame):
            sent.append(cmd.verb)
            result = ExecResult(cmd, posted_t=clock.now())
            draw(url, False)
            return result

    async def windows(frame):
        return [[0, 0, 800, 600]]

    draw(start, True)
    decider = LocalDecider()
    provider = FakeProvider(script=['press #2\ndone "Página aberta."\n'])
    executor = Recorder(DryRunBackend(), clock, killswitch)
    executor.s = SimpleNamespace(id="s_" + "a" * 32, owner=owner, local=False, mode="background",
                                 current=4, _ffv_delivered=receipt, stopping=stopping)
    brain = Brain(
        provider=provider, decider=decider, ring=frames, elements=tables, clock=clock, killswitch=killswitch,
        executor=executor, gate=SafetyGate(decider, live=True, mode="mutating", platform="windows"),
        config=BrainConfig(max_turns=1, early_done_threshold=None, dry_run=False, platform="windows",
                           app_client=True, background=True, language="pt", app_response_timeout_s=.05),
        printer=lambda s: None,
    )
    brain.target_windows = windows
    with redirect_stdout(StringIO()) as out:
        result = await asyncio.wait_for(brain.run(task), 12)
    assert brain.task == task and result.status == "unverified"
    assert sent == ["el_press", "done"]
    expected = [f"FFV_PAGE {executor.s.id} {code}"] if code else []
    if code == "delivery":
        expected = [f"FFV_DELIVERY_ONLY {executor.s.id} {receipt[1]}"]
    assert out.getvalue().splitlines() == expected


async def check_address():
    # Provide the engine's completion check with a synthetic Windows address
    # bar before and after a recorded press. No live executor or web request.
    from freefall.brain import done_state, table_proof

    start = "https://docs.example.org/"
    guide = start + "team/guide"

    def bar(seq, url):
        return parse_table(dict(table=f"t{seq}", frame_seq=seq, frame=[800, 600], elements=[address_bar(url)]))

    def reason(url, task, *, dry_run=False):
        tables = ElementStore()
        tables.put(bar(2, url))
        frame = SimpleNamespace(seq=2, width=800, height=600)
        context = SimpleNamespace(task=task, cfg=SimpleNamespace(dry_run=dry_run), elements=tables,
                                  ring=SimpleNamespace(newest=lambda: frame), _seq_at_mutation=1,
                                  _shows_last_input=lambda current: current is frame)
        previous = table_proof.Ran(turn=1, verb="el_press", ok=True, asked=False, table=bar(1, start))
        table_proof.record_for(context).lines.append(previous)
        result = done_state.navigation_reason(context)
        assert context.task == task and table_proof.record_for(context).lines == [previous]
        return result

    wrong = (start + "guide/team", "https://old.docs.example.org/team/guide", guide + "/archive",
             start + "team", "https://example.org/team/guide", "https://docs.example.org.evil.example/team/guide",
             guide + "s")
    valid = (guide, guide + "/", guide + "?ref=test", guide + "#intro", guide.replace("docs", "DOCS"))
    ignored = ("Não abras " + guide, "Escreve Abre " + guide, "Abre " + guide + " e volta",
               "Abre " + guide + "?q=test", "Abre " + guide + "#notes", "Abre https://user@docs.example.org/",
               "Abre https://docs.example.org:8443/", "Abre " + guide + "\nClica no botão")
    baseline = [reason(start, task) for task in ignored]
    before = sum(bool(reason(url, "Abre " + guide)) for url in wrong)
    adapter = runpy.run_path(str(Path(__file__).with_name("freefall_bridge.py")))["adapter"]
    with patch.object(done_state, "navigation_reason", done_state.navigation_reason), patch.object(Brain, "run", Brain.run):
        adapter(None).observe_local_results()
        for verb in ("Open ", "Abre ", "Abra ", "Abrir ", "Por favor, abre "):
            for url in (*wrong, start):
                assert reason(url, verb + guide), (verb, url)
            for url in valid:
                assert reason(url, verb + guide) is None, (verb, url)
            assert reason(start, verb + guide, dry_run=True) is None
        assert [reason(start, task) for task in ignored] == baseline
        for url in wrong:
            await check_planner("Abre " + guide, start, url, "wrong")
        await check_planner("Abre " + guide, start, guide, "unknown")
        await check_planner("Abre " + guide, start, start, "unchanged")
        await check_planner("Abre " + guide, start, wrong[0], None, owner=False)
        await check_planner("Mostra o guia", start, wrong[0], None)
        task = "Pedido de voz no Brave. Um só clique. Clica em Guia."
        receipt = (4, "c_000000000001")
        await check_planner(task, start, guide, "delivery", receipt=receipt)
        await check_planner(task, start, guide, None, receipt=receipt, stopping=True)
        await check_planner(task, start, guide, None, receipt=(3, receipt[1]))
        await check_planner(task, start, guide, None)
        await check_planner("Clica em Guia e continua", start, guide, None, receipt=receipt)
    print("PASS only a single acknowledged request can report delivery, never a stop or another task")
    print("PASS local checker kept unverified, one press, private page warning only for the owner")
    print(f"PASS Abre: {before}/7 wrong destinations rejected before, 7/7 after, 5 valid forms accepted")


async def check(cancel):
    clock, killswitch = SessionClock(), KillSwitch()
    frames, tables = FrameRing(), ElementStore()
    sent, window_reads = [], []
    started = asyncio.Event()
    display = DisplayGeometry(0, 0, 0, 800, 600, 1)

    def draw(name, button):
        frame = frames.push(Frame(b"\xff\xd8" + name.encode(), 800, 600, clock.now(), display=display))
        frame.changed = True
        item = dict(n=5, role="button", title=button, x=50, y=30, w=128, h=44)
        tables.put(parse_table(dict(table=name, frame_seq=frame.seq, frame=[800, 600], elements=[item])))

    async def redraw():
        await started.wait()
        for i in range(16):
            await asyncio.sleep(.1)
            draw(f"t{i}", "A carregar")
            if cancel and i == 3:
                killswitch.trigger("test stop")
                return
        draw("ready", "Azul")

    # The Windows gate is active, but this executor only records calls.
    class Recorder(Executor):
        async def execute(self, cmd, frame):
            sent.append((cmd.verb, cmd.args.get("table"), cmd.args.get("el")))
            started.set()
            return ExecResult(cmd, posted_t=clock.now())

    async def windows(frame):
        window_reads.append(frame.seq)
        return [[0, 0, 800, 600]]

    # Reuse the element ID. A stale press would hit a different button.
    draw("start", "Mostrar cores")
    decider = LocalDecider()
    brain = Brain(
        provider=FakeProvider(script=['press #5\npress "Azul"\ndone\n']),
        decider=decider, ring=frames, elements=tables, clock=clock, killswitch=killswitch,
        executor=Recorder(DryRunBackend(), clock, killswitch),
        gate=SafetyGate(decider, live=True, mode="mutating", platform="windows"),
        config=BrainConfig(max_turns=1, early_done_threshold=None, verify_done=False,
                           replan_check=True, app_response_timeout_s=.05),
        printer=lambda s: None,
    )
    brain.target_windows = windows
    activity = asyncio.create_task(redraw())
    try:
        task = brain.run("Mostra as cores e clica no botão Azul quando aparecer.")
        result = await asyncio.wait_for(task, 12)
        first = [("el_press", "start", 5)]
        if cancel:
            assert result.status == "stopped" and sent == first
        else:
            assert len(set(window_reads)) >= 2
            assert result.status == "done"
            assert sent == first + [("el_press", "ready", 5), ("done", None, None)]
    finally:
        activity.cancel()
        with suppress(asyncio.CancelledError):
            await activity


if __name__ == "__main__":
    if __version__ == "0.6.0":
        asyncio.run(check_address())
    asyncio.run(check(cancel=False))
    asyncio.run(check(cancel=True))
    print("PASS delayed named button, same window, no stale input and stop while loading")
