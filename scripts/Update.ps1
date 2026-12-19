#requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Repository,
    [switch]$Apply,
    [ValidateRange(0,2147483647)][int]$WaitForProcessId = 0
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding($false)
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'OmniCommanderAI.exe'
$lock = $stage = $instance = $null

function Get-Identity([string]$Path) {
    $id = [Reflection.AssemblyName]::GetAssemblyName($Path)
    if ($id.Name -cne 'OmniCommanderAI') { throw 'Aplicação incorreta.' }
    return $id.Version
}
function Get-Signer([string]$Path) {
    $auth = Get-AuthenticodeSignature -LiteralPath $Path
    if ($auth.Status -ne 'Valid' -or !$auth.SignerCertificate) {
        throw 'A atualização automática exige uma assinatura Authenticode válida em ambas as versões.'
    }
    return $auth.SignerCertificate.Thumbprint
}
function Test-Candidate([string]$Path, $WaitOn = $null) {
    $guard = [IO.File]::OpenRead($Path)
    try {
        if ((Get-Signer $Path) -ne $signer -or (Get-Identity $Path) -ne $version) {
            throw 'O certificado ou a versão da atualização não corresponde.'
        }
        $test = Start-Process -FilePath $Path -ArgumentList '--self-test' -WorkingDirectory (Split-Path -Parent $Path) -PassThru
        if (!$test.WaitForExit(60000)) {
            $test.Kill()
            $test.WaitForExit()
            throw 'O teste de compatibilidade excedeu 60 segundos.'
        }
        if ($test.ExitCode -ne 0) { throw 'O teste de compatibilidade falhou.' }
        if ($WaitOn) { $WaitOn.WaitForExit() }
    } finally { $guard.Dispose() }
}

try {
    if ($Repository -cnotmatch '\A[a-zA-Z0-9][a-zA-Z0-9-]{0,38}/[a-zA-Z0-9_-][a-zA-Z0-9_.-]{0,99}\z') {
        throw 'Indica o repositório no formato utilizador/projeto.'
    }
    if ($WaitForProcessId) {
        $instance = Get-Process -Id $WaitForProcessId -ErrorAction SilentlyContinue
        if ($instance -and $instance.MainModule.FileName -ne $exe) {
            throw 'O processo indicado pertence a outra aplicação.'
        }
        if ($instance) { [void]$instance.Handle }
    }
    $installed = Get-Identity $exe
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $release = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repository/releases/latest" -UserAgent 'OmniCommanderAI' -TimeoutSec 20
    if ($release.prerelease -or $release.draft -or $release.tag_name -cnotmatch '\Av(\d+\.\d+\.\d+)\z') {
        throw 'O GitHub não devolveu uma versão estável válida.'
    }
    $version = [version]($Matches[1] + '.0')
    if ($version -le $installed) { Write-Output "Versão instalada atualizada ($installed)."; exit 0 }
    if (!$Apply) { Write-Output "Disponível $version (instalada $installed)."; exit 2 }

    $asset = @($release.assets | Where-Object { $_.name -ceq 'OmniCommanderAI.exe' })
    if ($asset.Count -ne 1 -or $asset[0].size -le 0 -or $asset[0].size -gt 16MB) {
        throw 'Executável ausente ou acima do limite de 16 MiB.'
    }
    $lock = [IO.File]::Open((Join-Path $root '.update.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
    if ((Get-Identity $exe) -ne $installed) { throw 'A versão instalada mudou. Repete a verificação.' }
    $signer = Get-Signer $exe
    $stage = Join-Path $root ('.stage-' + [guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($stage)
    $next = Join-Path $stage 'OmniCommanderAI.exe'
    $url = "https://github.com/$Repository/releases/download/$($release.tag_name)/OmniCommanderAI.exe"
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $next -TimeoutSec 120 -UserAgent 'OmniCommanderAI'
    if ((Get-Item -LiteralPath $next).Length -ne $asset[0].size) { throw 'Transferência incompleta.' }
    Test-Candidate $next $instance
    if ((Get-Identity $exe) -ne $installed -or (Get-Signer $exe) -ne $signer) {
        throw 'A aplicação foi alterada durante a transferência.'
    }
    $previous = Join-Path $root 'OmniCommanderAI.previous.exe'
    [IO.File]::Replace($next, $exe, $previous)
    try { Test-Candidate $exe }
    catch {
        [IO.File]::Replace($previous, $exe, $next)
        throw
    }
    Write-Output "Atualizada para $version. A versão anterior ficou guardada."
    exit 0
} catch {
    Write-Output $_.Exception.Message
    exit 1
} finally {
    if ($stage -and (Test-Path -LiteralPath $stage)) {
        Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
    }
    if ($instance) { $instance.Dispose() }
    if ($lock) { $lock.Dispose() }
}
