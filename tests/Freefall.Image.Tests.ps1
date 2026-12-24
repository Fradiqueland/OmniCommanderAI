#requires -Version 5.1
# Opt-in, disposable Windows x64 environment only. Fetches both release images.
# Use administrative extraction only. Never install an MSI or invoke the GUI.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne 'Win32NT' -or -not [Environment]::Is64BitOperatingSystem) {
    throw 'Use a disposable Windows x64 environment.'
}
. (Join-Path $PSScriptRoot 'ModuleFunctions.ps1')

function Test-Bridge([string]$Path, [string]$Version) {
    if ((Get-FreefallVersion $Path) -ne $Version) { throw "Expected Freefall $Version" }
    & (Join-Path $Path 'brain\python\python.exe') -I -B -X utf8 (Join-Path $PSScriptRoot 'freefall_bridge.py')
    if ($LASTEXITCODE -ne 0) { throw "Freefall $Version bridge failed" }
}

$previousTls = [Net.ServicePointManager]::SecurityProtocol
$previousLocal = $env:LOCALAPPDATA
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('omni-ff-' + [guid]::NewGuid().ToString('N').Substring(0, 12))
$null = [IO.Directory]::CreateDirectory($fixture)
try {
    $env:LOCALAPPDATA = $fixture
    [Net.ServicePointManager]::SecurityProtocol = $previousTls -bor [Net.SecurityProtocolType]::Tls12
    $root = Join-Path $fixture 'OmniCommanderAI'
    $parent = Join-Path $root 'runtime-freefall'
    $target = Join-Path $parent 'Freefall'
    $null = [IO.Directory]::CreateDirectory($parent)
    $settings = Join-Path $root 'preferences.json'
    [IO.File]::WriteAllText($settings, '{"Pause":2,"Auto":false,"Continuous":false,"Sound":false}')
    $before = (Get-FileHash -LiteralPath $settings).Hash

    $msi = Join-Path $fixture 'Freefall-windows-x64.msi'
    Save-VerifiedFile 'https://github.com/walidboulanouar/freefall/releases/download/v0.3.0/Freefall-windows-x64.msi' $msi '3d8e58fe9de50db96f83176f8855cac56ed002b3a0c885660820832f03c96da9'
    $source = Expand-FreefallImage $msi (Join-Path $fixture 'old')
    [IO.Directory]::Move($source, $target)
    & $scriptPath -Freefall
    Test-Bridge $target '0.3.0'
    & $scriptPath -UpdateFreefall
    Test-Bridge $target '0.3.1'
    & $scriptPath -UpdateFreefall
    $copies = @(Get-ChildItem -LiteralPath $parent -Filter 'Freefall-backup-0.3.0-*')
    if ($copies.Count -ne 1 -or (Get-FreefallVersion $copies[0].FullName) -ne '0.3.0' -or
        (Get-FreefallVersion $target) -ne '0.3.1' -or (Get-FileHash -LiteralPath $settings).Hash -ne $before) {
        throw 'Windows image upgrade, backup or settings failed'
    }
    Write-Output 'PASS Windows Installer /a, both complete images, 0.3.0 to 0.3.1, repeat, backup and preferences'
} finally {
    [Net.ServicePointManager]::SecurityProtocol = $previousTls
    $env:LOCALAPPDATA = $previousLocal
    Remove-Item -LiteralPath $fixture -Recurse -Force
}
