"""Test only a new, headless, offline Brave profile on the disposable runner."""
import asyncio
import itertools
import json
from pathlib import Path
import re
import subprocess
import sys
import tempfile

from websockets.asyncio.client import connect

sys.path.insert(0, str(Path(__file__).resolve().parent))
from freefall_bridge import adapter, check_clicks


COLORS = ["azul", "vermelho", "verde"]
PAGE = """(async () => {
    if (!navigator.brave || !await navigator.brave.isBrave()) return null;
    document.documentElement.lang = 'pt-PT';
    window.events = [];
    const targets = {};
    for (const [name, color] of [['verde','green'], ['azul','blue'], ['vermelho','red']]) {
        const el = document.createElement('button');
        el.textContent = name;
        el.style.cssText = 'width:120px;height:64px;margin:18px;color:white;background:' + color;
        el.onclick = e => events.push([name, e.isTrusted]);
        document.body.appendChild(el);
        const rect = el.getBoundingClientRect();
        targets[name] = [rect.x + rect.width / 2, rect.y + rect.height / 2];
    }
    return targets;
})()"""


async def exercise(socket, profile, cases):
    ids = itertools.count(1)
    session = None

    async def call(method, **params):
        msg = dict(id=next(ids), method=method, params=params)
        if session is not None:
            msg["sessionId"] = session
        await socket.send(json.dumps(msg))
        while True:
            reply = json.loads(await asyncio.wait_for(socket.recv(), 10))
            if reply.get("id") == msg["id"]:
                assert "result" in reply, method
                return reply["result"]

    target = await call("Target.createTarget", url="about:blank")
    session = (await call("Target.attachToTarget", targetId=target["targetId"], flatten=True))["sessionId"]
    await call("Network.enable")
    await call("Network.emulateNetworkConditions", offline=True, latency=0, downloadThroughput=0, uploadThroughput=0)

    async def evaluate(code):
        reply = await call("Runtime.evaluate", expression=code, awaitPromise=True, returnByValue=True)
        assert "exceptionDetails" not in reply
        return reply["result"]["value"]

    async def click(x, y):
        for event in ("mousePressed", "mouseReleased"):
            await call("Input.dispatchMouseEvent", type=event, x=x, y=y, button="left", clickCount=1)

    controls = await evaluate(PAGE)
    assert controls and set(controls) == set(COLORS)
    for label, names, by_element, lose_last in cases:
        if not names:
            raise AssertionError("No matching voice targets")
        await evaluate("window.events = []")
        positions = [tuple(controls[name]) for name in names + ["azul"]]
        await check_clicks(adapter(profile), positions, click, count=len(names),
                           by_element=by_element, lose_last=lose_last)
        received = await evaluate("window.events")
        assert received == [[name, True] for name in names], (names, received)
        print("PASS Brave", label, "trusted clicks", len(names), "no extra input")
    session = None
    await call("Browser.close")


def classifications(summary, prefix):
    rows = re.findall(r"(?m)^" + re.escape(prefix) + r"pt-PT (\d\d) expected (\w+) detected (\w+)$",
                      summary.read_text(encoding="utf-8-sig"))
    expected = (COLORS + ["stop"]) * 3 + ["none", "none"]
    assert [(i, k) for i, k, _ in rows] == [(f"{n:02d}", color) for n, color in enumerate(expected)]
    assert all(got in ("none", want) for _, want, got in rows)
    return [got for _, _, got in rows]


def voice_cases(summary, comparison=None):
    labels = classifications(summary, "")
    cases = [("known", COLORS, False, True), ("element", COLORS, True, True),
             ("synthetic voice", [got for got in labels if got in COLORS], False, True)]
    if comparison:
        other = classifications(comparison, "Parakeet ")
        # Never combine different takes, supply a missing target or infer a stop.
        for take in range(3):
            group = other[4 * take:4 * take + 4]
            if group == COLORS + ["stop"]:
                cases.append((f"Parakeet take {take+1} with stop", group[:3], True, False))
        assert len(cases) > 3, "No complete Portuguese sequence with a recognized stop"
    return cases


async def main(program, summary, comparison=None):
    cases = voice_cases(summary, comparison)
    with tempfile.TemporaryDirectory() as profile:
        command = [str(program), "--headless=new", "--no-first-run", "--disable-sync", "--disable-extensions",
                   "--no-default-browser-check", "--disable-background-networking", "--disable-component-update",
                   "--host-resolver-rules=MAP * ~NOTFOUND", "--remote-debugging-address=127.0.0.1",
                   "--remote-debugging-port=0", "--user-data-dir=" + profile, "about:blank"]
        browser = subprocess.Popen(command, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        try:
            path = Path(profile) / "DevToolsActivePort"
            for _ in range(300):
                if path.exists() and len(path.read_text().splitlines()) == 2:
                    break
                assert browser.poll() is None, "Brave exited before opening its temporary profile"
                await asyncio.sleep(.1)
            port, route = path.read_text().splitlines()
            assert 0 < int(port) < 65536 and re.fullmatch(r"/devtools/browser/[\da-f-]+", route)
            async with connect(f"ws://127.0.0.1:{int(port)}{route}", proxy=None, open_timeout=10) as socket:
                await asyncio.wait_for(exercise(socket, profile, cases), timeout=60)
        finally:
            try:
                browser.wait(10)
            except subprocess.TimeoutExpired:
                browser.kill()
                browser.wait()


if __name__ == "__main__":
    asyncio.run(main(*map(Path, sys.argv[1:])))
