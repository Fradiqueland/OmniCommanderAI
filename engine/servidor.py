"""Freefall MCP over stdio. Route only to a running Freefall client, never to desktop fallback."""
import asyncio
import json
import os
from pathlib import Path
import re
import socket
import sys

from freefall.mcp import Bridge, build
from freefall.server import socket_path

ROOT = Path(__file__).resolve().parent


def _loopback():
    """Return listener and established (port, PID) pairs on IPv4 loopback only."""
    import ctypes as ct
    from ctypes.wintypes import DWORD, BOOL

    # IP Helper, TCP_TABLE_OWNER_PID_ALL. Each MIB_TCPROW_OWNER_PID consists
    # of six DWORDs. The addresses and low 16 bits of the ports are network order.
    table = ct.WinDLL("iphlpapi").GetExtendedTcpTable
    table.argtypes = [ct.c_void_p, ct.POINTER(DWORD), BOOL, DWORD, ct.c_int, DWORD]
    table.restype = DWORD
    size = DWORD(0)
    buffer = None
    for _ in range(4):
        error = table(buffer, ct.byref(size), False, socket.AF_INET, 5, 0)
        if error == 0 and buffer is not None:
            break
        if error != 122 or not 4 <= size.value <= 32 * 1024 * 1024:  # ERROR_INSUFFICIENT_BUFFER
            raise OSError
        buffer = ct.create_string_buffer(size.value)
    else:
        raise OSError
    count = DWORD.from_buffer(buffer).value
    if 4 + 24 * count > len(buffer):
        raise OSError
    local = int.from_bytes(socket.inet_aton("127.0.0.1"), "little")
    listening, connected = set(), set()
    for state, address, port, remote, _, pid in ((DWORD * 6) * count).from_buffer(buffer, 4):
        if address == local and pid:
            if state == 2:  # MIB_TCP_STATE_LISTEN
                listening.add((socket.ntohs(port & 0xffff), pid))
            elif state == 5 and remote == local:  # MIB_TCP_STATE_ESTAB
                connected.add((socket.ntohs(port & 0xffff), pid))
    return listening, connected


def _kind(pid, port):
    # All supported Freefall MSI images include CPython's local WMI helper.
    # Ask only for an already matched socket owner in this Windows session.
    import ctypes as ct
    from ctypes.wintypes import DWORD
    import _wmi

    session = DWORD()
    if not ct.windll.kernel32.ProcessIdToSessionId(os.getpid(), ct.byref(session)):
        raise OSError
    info = _wmi.exec_query(
        f"SELECT ExecutablePath,CommandLine FROM Win32_Process WHERE ProcessId={pid} "
        f"AND SessionId={session.value} AND Name='python.exe'")
    fields = dict(item.split("=", 1) for item in info.split("\0") if "=" in item)
    if os.path.normcase(fields.get("ExecutablePath", "")) != os.path.normcase(sys.executable):
        return None
    return _command_kind(fields.get("CommandLine", ""), port)


def _command_kind(cmd, port):
    # Match the script or module being executed, never a lookalike argument
    # passed to an unrelated script in the same interpreter.
    start = re.match(r'\s*(?:"[^"]+"|[^\s"]+)\s+(?:(?:-[IBuEsO]+|-X\s*utf8(?:=[01])?)\s+)*', cmd)
    if not start:
        return None
    target = cmd[start.end():].strip()
    voice = Path(os.environ["LOCALAPPDATA"]) / "FreefallVoz" / "ligacao.py"
    for path in (voice, ROOT / "ligacao.py"):
        if re.fullmatch(r'("?)' + re.escape(str(path)) + r'\1\s+' + str(port), target, re.I):
            return "voz"
    if re.match(r"-m\s+freefall\.cli\s+serve(?:\s|$)", target, re.I):
        ports = re.findall(r"\s--port(?:=|\s+)([0-9]{1,5})(?=\s|$)", target)
        if len(ports) == len(re.findall(r"\s--port\b", target)) <= 1 and port == (int(ports[0]) if ports else 8765):
            return "freefall"
    return None


def _candidates():
    directory = Path.home() / ".freefall"
    try:
        with os.scandir(directory) as entries:
            files = [(int(m[1]), Path(e.path)) for e in entries
                     if (m := re.fullmatch(r"control-([1-9][0-9]{0,4})\.json", e.name, re.I))
                     and int(m[1]) <= 65535 and e.is_file(follow_symlinks=False)]
    except FileNotFoundError:
        return
    if not files:
        return
    listening, connected = _loopback()
    for port, path in files:
        owners = {pid for local, pid in connected if local == port}
        if not owners:
            continue
        try:
            with path.open("rb") as handle:
                raw = handle.read(4097)
        except FileNotFoundError:
            continue
        if len(raw) > 4096:
            raise ValueError
        endpoint = json.loads(raw)
        control = endpoint.get("port") if isinstance(endpoint, dict) else None
        if (type(control) is not int or not 1 <= control <= 65535
                or not isinstance(endpoint.get("token"), str) or not endpoint["token"]):
            continue
        for pid in owners:
            if (control, pid) in listening and (kind := _kind(pid, port)):
                yield dict(kind=kind, port=port, control=control, pid=pid)


def active():
    try:
        rows = list(_candidates())
    except (ImportError, OSError, ValueError, KeyError):
        raise ValueError("Não foi possível verificar a sessão local do Freefall.") from None
    if len(rows) > 1:
        raise ValueError("Há várias sessões do Freefall. Mantém apenas a pretendida.")
    return rows[0] if rows else None


class PrivateBridge(Bridge):
    async def call(self,op,**args):
        row=await asyncio.to_thread(active)
        if not row:
            if op=="tasks": return []
            raise ValueError("Sem cliente Freefall ativo. A captura automática do ambiente de trabalho está desativada.")
        path=socket_path(row["port"])
        endpoint=json.loads(path.read_text(encoding="utf-8"))
        if endpoint["port"]!=row["control"]: raise ValueError("A sessão mudou.")
        conn=await self._open_windows(path)
        if not conn: raise ValueError("A sessão terminou.")
        reader,writer,token=conn
        try:
            # A reused port must not receive a credential or a pending operation.
            if (writer.get_extra_info("peername")[:2] != ("127.0.0.1", row["control"])
                    or await asyncio.to_thread(active) != row):
                raise ValueError("A sessão mudou.")
            writer.write(json.dumps(dict(op=op,token=token,**args)).encode()+b"\n")
            await writer.drain()
            data=json.loads(await asyncio.wait_for(reader.readline(),timeout=100))
            if "error" in data: raise ValueError(data["error"])
            if "value" not in data: raise ValueError("O cliente foi desligado.")
            return data["value"]
        finally:
            writer.close()
            await writer.wait_closed()

server=build(bridge=PrivateBridge())

@server.tool()
async def freefall_status() -> dict:
    """Check whether one live local Freefall or Freefall Voz client is connected. No screen capture."""
    row=await asyncio.to_thread(active)
    return dict(mcp="stdio",client=row["kind"] if row else None,connected=bool(row),desktop_fallback=False)

if __name__=="__main__":
    server.run(transport="stdio")
