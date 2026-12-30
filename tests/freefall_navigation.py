"""Exercise a delayed page using only synthetic frames and an in-memory sink."""
import asyncio
from contextlib import suppress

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
    asyncio.run(check(cancel=False))
    asyncio.run(check(cancel=True))
    print("PASS delayed named button, same window, no stale input and stop while loading")
