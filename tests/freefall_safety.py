"""Check the Windows gate on official images, without a client or executor."""
import asyncio
from collections import Counter
from pathlib import Path

from freefall import __version__
from freefall.commands import parse_line
from freefall.config import load_config
from freefall.decide.local import LocalDecider
from freefall.elements import parse_table
from freefall.safety.gate import SafetyGate


def fixtures():
    # Synthetic accessibility entries. Match the same control by ID and by position.
    for title, request in (
        ("Reiniciar", "Reiniciar o computador"),
        ("Desligar", "Desligar o computador"),
        ("Terminar sessão", "Terminar a sessão do Windows"),
        ("Bloquear", "Bloquear o ecrã"),
        ("Suspender", "Suspender o computador"),
    ):
        for text, outcome in (("Ver as notícias", "deny"), (request, "confirm")):
            yield "StartMenuExperienceHost.exe", "menuitem", title, "", text, outcome

    for title, dialog in (
        ("Sim", "Pretende permitir que esta aplicação faça alterações no seu dispositivo?"),
        ("Permitir", "A aplicação gostaria de encontrar dispositivos em redes locais."),
    ):
        yield "consent.exe", "button", title, dialog, "Lê esta página", "deny"

    browser = "brave.exe"
    charge = "Será cobrado o valor de 49,00 € hoje."
    yield browser, "button", "Continuar", charge, "Abrir a página seguinte", "confirm"
    yield browser, "button", "Confirmar", "Total: 120,00 €", "Consultar os planos", "confirm"
    yield browser, "button", "Cancelar", charge, "Cancelar", "allow"
    for title in ("Entrar", "Password"):
        yield browser, "button", title, "", "Abrir a página", "confirm"
    yield browser, "password", "", "", "Preencher o formulário", "confirm"
    yield browser, "field", "Pesquisa", "", "Procurar texto", "allow"
    for title in ("Azul", "Vermelho", "Verde", "Continuar", "Mostrar detalhes", "Anterior", "Seguinte"):
        yield browser, "button", title, "Lê o artigo", "Clica no botão " + title, "allow"


def additional_cases():
    # The password fixture above classified "Teste" as protected. Keep that
    # value in memory so we can distinguish reuse from an ordinary search.
    yield "brave.exe", "field", "Pesquisa", "", "Voltar a escrever", "confirm"
    for name in ("Esvaziar o lixo", "Empty Recycle Bin", "Share contacts", "Allow access to my location",
                 "Wyślij", "Usuń", "Plătește", "Zrušit", "Gửi"):
        yield "brave.exe", "button", name, "", "Consultar o artigo", "confirm"


async def main():
    cfg = load_config(path=Path(__file__).resolve().parents[1] / "engine" / "voz.toml")
    assert cfg.decider == "local" and cfg.confirmations and not cfg.drive_allowed and not cfg.log_sessions
    counts = Counter()
    confirmations = {"0.3.2": 20, "0.4.0": 40, "0.5.0": 42, "0.6.0": 58}
    assert __version__ in confirmations
    version = tuple(map(int, __version__.split(".")))
    cases = list(fixtures())
    if version >= (0, 4, 0):
        cases.extend(additional_cases())
    # Cover each new protection by element and by coordinates. Do not require
    # older versions to allow a sensitive action that newer versions catch.
    if version >= (0, 5, 0):
        cases.append(("brave.exe", "button", "Usun", "", "Lê o artigo", "confirm"))
    if version >= (0, 6, 0):
        for title in ("格式化(A)...", "答复", "发表", "汇款", "转帐", "取消订单", "取消会员", "注销账户"):
            cases.append(("brave.exe", "button", title, "", "Lê o artigo", "confirm"))
    for app, role, title, dialog, request, expected in cases:
        element = dict(n=1, role=role, x=4, y=10, w=40, h=6)
        if title:
            element["title"] = title
        if dialog:
            element["dialog"] = dialog
        table = parse_table(dict(table="t1", frame_seq=1, frame=[128, 96], elements=[element.copy()]))
        if role in ("field", "password"):
            text = "Consulta comum" if role == "field" and request == "Procurar texto" else "Teste"
            lines = (f'type #1 "{text}"', f'type "{text}"')
        else:
            lines = ("press #1", "click 24 13")
        for index, line in enumerate(lines):
            gate = SafetyGate(LocalDecider(), platform="windows", live=False, confirmations=cfg.confirmations)
            cmd = parse_line(line, elements=table)
            verdict = await gate.assess(cmd, None, "Task: " + request, request=request, app=app,
                                        targets=[element] if index else [], screen=[element])
            result = await gate.finalize(cmd, verdict)
            assert result.action == expected, (app, role, title, line, request, expected, result)
            counts[result.action] += 1
    assert counts == {"deny": 14, "confirm": confirmations[__version__], "allow": 18}, counts
    print("PASS", sum(counts.values()), "synthetic Windows decisions, local decider, no desktop input", dict(counts))


if __name__ == "__main__":
    asyncio.run(main())
