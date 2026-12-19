#requires -Version 5.1
[CmdletBinding()]
param([switch]$DesktopShortcut, [switch]$NoStartMenu)

$ErrorActionPreference = 'Stop'
$source = Split-Path -Parent $PSScriptRoot
$base = Join-Path $env:LOCALAPPDATA 'OmniCommanderAI'
$target = Join-Path $base 'app'
$exe = Join-Path $target 'OmniCommanderAI.exe'

function Add-Shortcut([string]$Folder) {
    $location = [Environment]::GetFolderPath($Folder)
    $shell = New-Object -ComObject WScript.Shell
    $link = $shell.CreateShortcut((Join-Path $location 'OmniCommander AI.lnk'))
    $link.TargetPath = $exe
    $link.WorkingDirectory = $target
    $link.IconLocation = "$exe,0"
    $link.Save()
}

if ($target -ne $source) {
    if (Test-Path -LiteralPath $target) {
        throw "Já existe uma instalação em $target. Fecha a aplicação e muda o nome dessa pasta antes de reinstalar manualmente."
    }
    $stage = Join-Path $base ('.install-' + [guid]::NewGuid().ToString('N'))
    try {
        $scripts = Join-Path $stage 'scripts'
        [void][IO.Directory]::CreateDirectory($scripts)
        $next = Join-Path $stage 'OmniCommanderAI.exe'
        Copy-Item -LiteralPath (Join-Path $source 'OmniCommanderAI.exe') -Destination $next
        foreach ($scriptName in @('Install.ps1', 'Update.ps1')) {
            Copy-Item -LiteralPath (Join-Path $PSScriptRoot $scriptName) -Destination $scripts
        }
        $modules = Join-Path $PSScriptRoot 'Modules.ps1'
        if (Test-Path -LiteralPath $modules -PathType Leaf) {
            Copy-Item -LiteralPath $modules -Destination $scripts
        }
        $test = Start-Process -FilePath $next -ArgumentList '--self-test' -WorkingDirectory $stage -PassThru
        if (!$test.WaitForExit(60000)) {
            $test.Kill()
            $test.WaitForExit()
            throw 'O teste de instalação excedeu 60 segundos.'
        }
        if ($test.ExitCode -ne 0) { throw 'O teste de instalação falhou.' }
        [IO.Directory]::Move($stage, $target)
    } finally {
        if (Test-Path -LiteralPath $stage) {
            Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}
if (!$NoStartMenu) { Add-Shortcut 'Programs' }
if ($DesktopShortcut) { Add-Shortcut 'DesktopDirectory' }
Write-Output "Instalado em $exe"
