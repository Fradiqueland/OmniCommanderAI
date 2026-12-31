"""Freefall MCP over stdio. Route only to a running Freefall client, never to desktop fallback."""
import asyncio, json, os, subprocess, sys
from pathlib import Path
from freefall.mcp import Bridge, build
from freefall.server import socket_path

ROOT = Path(__file__).resolve().parent
PS = Path(os.environ["SystemRoot"]) / "System32/WindowsPowerShell/v1.0/powershell.exe"
# Inspect the installed Freefall Python processes only. Do not copy tokens or command lines.
SELECT = r"""
$ErrorActionPreference='Stop'
if(!$env:COMPUTERNAME){$env:COMPUTERNAME=[Environment]::MachineName}
$session=[Diagnostics.Process]::GetCurrentProcess().SessionId
$py=$env:FFV_MCP_PY
$voice=[regex]::Escape($env:FFV_MCP_VOICE)
$omni=[regex]::Escape($env:FFV_MCP_OMNI)
# Query local WMI directly, without starting a CIM session or discovering
# modules on the client's search path. Session and process IDs are integers.
function Read-LocalRows([string]$scope, [string]$query) {
 $searcher=[System.Management.ManagementObjectSearcher]::new($scope,$query)
 try { $searcher.Get() } finally { $searcher.Dispose() }
}
$processes=Read-LocalRows 'root\cimv2' ('SELECT ProcessId,ExecutablePath,CommandLine FROM Win32_Process WHERE Name=''python.exe'' AND SessionId='+[uint32]$session)
$found=foreach($p in $processes){
 if($p.ExecutablePath -ne $py){continue}
 $cmd=$p.CommandLine
 if($cmd -match ('(?i)\s\x22?(?:'+$voice+'|'+$omni+')\x22?\s+(\d+)\s*$')){
  $port=[int]$Matches[1];$kind='voz'
 }elseif($cmd -match '(?i)\s-m\s+freefall\.cli\s+serve(?:\s|$)'){
  $port=8765
  if($cmd -match '--port[= ]+(\d+)'){$port=[int]$Matches[1]}
  $kind='freefall'
 }else{continue}
 if($port -lt 1 -or $port -gt 65535){continue}
 $ep=Join-Path $env:USERPROFILE ('.freefall\control-'+$port+'.json')
 if(!(Test-Path -LiteralPath $ep)){continue}
 $ctl=[int]((Get-Content -LiteralPath $ep -Raw|ConvertFrom-Json).port)
 $sockets=Read-LocalRows 'root\StandardCimv2' ('SELECT LocalPort,State FROM MSFT_NetTCPConnection WHERE LocalAddress=''127.0.0.1'' AND OwningProcess='+[uint32]$p.ProcessId)
 $listener=$sockets|Where-Object {$_.LocalPort -eq $ctl -and $_.State -eq [int][Net.NetworkInformation.TcpState]::Listen}
 $client=$sockets|Where-Object {$_.LocalPort -eq $port -and $_.State -eq [int][Net.NetworkInformation.TcpState]::Established}
 if($listener -and $client){
  [pscustomobject]@{kind=$kind;port=$port;control=$ctl}
 }
}
ConvertTo-Json -Compress -InputObject @($found | Where-Object { $null -ne $_ })
"""
def active():
    # Without a control file even a running process cannot accept an MCP
    # request. Avoid starting PowerShell or creating a directory in this case.
    try:
        with os.scandir(Path.home() / ".freefall") as entries:
            if not any(e.name.lower().startswith("control-") and e.name.lower().endswith(".json")
                       for e in entries):
                return None
    except FileNotFoundError:
        return None
    except OSError:
        raise ValueError("Não foi possível consultar os pontos de ligação do Freefall.") from None

    env = dict(os.environ, FFV_MCP_PY=sys.executable, FFV_MCP_OMNI=str(ROOT / "ligacao.py"),
               FFV_MCP_VOICE=str(Path(os.environ["LOCALAPPDATA"]) / "FreefallVoz" / "ligacao.py"))
    env["PSModulePath"] = str(PS.parent / "Modules")
    env.setdefault("SystemDrive", PS.drive)
    try:
        # The parent's stdin carries MCP requests and must never enter the discovery process.
        result = subprocess.run([str(PS), "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", SELECT],
                                env=env, stdin=subprocess.DEVNULL, capture_output=True, timeout=12,
                                check=True, creationflags=subprocess.CREATE_NO_WINDOW)
        rows = json.loads(result.stdout)
        if not isinstance(rows, list) or any(
                not isinstance(r, dict) or r.get("kind") not in ("voz", "freefall")
                or any(type(r.get(k)) is not int or not 1 <= r[k] <= 65535 for k in ("port", "control"))
                for r in rows):
            raise ValueError
    except subprocess.TimeoutExpired:
        raise ValueError("O Windows demorou demasiado a verificar a sessão do Freefall.") from None
    except (OSError, subprocess.SubprocessError, ValueError):
        raise ValueError("Não foi possível verificar a sessão local do Freefall.") from None
    if len(rows)>1: raise ValueError("Há várias sessões do Freefall. Mantém apenas a pretendida.")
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
            if writer.get_extra_info("peername")[1]!=row["control"]: raise ValueError("A sessão mudou.")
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
