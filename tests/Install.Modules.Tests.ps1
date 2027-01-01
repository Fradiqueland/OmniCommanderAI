#requires -Version 5.1
# Opt-in test for a disposable, clean Windows x64 runner after Build.ps1 -Test.
# No shortcuts, login, desktop client, microphone, or npm lifecycle scripts.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne 'Win32NT' -or -not [Environment]::Is64BitOperatingSystem) {
    throw 'Use a disposable Windows x64 environment.'
}
. (Join-Path $PSScriptRoot 'ModuleFunctions.ps1')
$package = Join-Path (Split-Path -Parent $PSScriptRoot) 'dist\OmniCommanderAI-0.1.0-win-x64.zip'
$temp = Join-Path ([IO.Path]::GetTempPath()) ('omni-all-' + [guid]::NewGuid().ToString('N').Substring(0, 10))
$previousTls = [Net.ServicePointManager]::SecurityProtocol
$variables = @{
    LOCALAPPDATA = $temp
    APPDATA = (Join-Path $temp 'roaming')
    OMNI_NODE = $null
    NPM_CONFIG_CACHE = (Join-Path $temp 'cache')
    NPM_CONFIG_USERCONFIG = (Join-Path $temp 'empty.npmrc')
    NPM_CONFIG_IGNORE_SCRIPTS = 'true'
    NO_UPDATE_NOTIFIER = '1'
}
$saved = @{}
try {
    $null = [IO.Directory]::CreateDirectory($temp)
    foreach ($key in $variables.Keys) {
        $saved[$key] = [Environment]::GetEnvironmentVariable($key)
        [Environment]::SetEnvironmentVariable($key, $variables[$key])
    }
    [Net.ServicePointManager]::SecurityProtocol = $previousTls -bor [Net.SecurityProtocolType]::Tls12
    [IO.File]::WriteAllText($env:NPM_CONFIG_USERCONFIG, '')
    $root = Join-Path $temp 'OmniCommanderAI'
    $null = [IO.Directory]::CreateDirectory($root)
    $settings = Join-Path $root 'preferences.json'
    [IO.File]::WriteAllText($settings, '{"Pause":2,"Mode":1,"Auto":false,"Continuous":false,"Sound":false,"Updates":false}')
    $before = (Get-FileHash -LiteralPath $settings).Hash
    $unpacked = Join-Path $temp 'portable'
    Expand-Archive -LiteralPath $package -DestinationPath $unpacked
    & (Join-Path $unpacked 'scripts\Install.ps1') -NoStartMenu
    $installed = Join-Path $root 'app\scripts\Modules.ps1'
    if ((Get-FileHash -LiteralPath $installed).Hash -ne (Get-FileHash -LiteralPath $scriptPath).Hash) {
        throw 'The installed module script differs from the tested source'
    }
    # Read the installed resources without executing the application entry point.
    $exe = Join-Path $root 'app\OmniCommanderAI.exe'
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($exe))
    $source = Join-Path (Split-Path -Parent $PSScriptRoot) 'engine'
    foreach ($name in 'servidor.py','ligacao.py','voz.toml') {
        $stream = $assembly.GetManifestResourceStream($name)
        if (!$stream) { throw "Missing installed resource $name" }
        try {
            $expected = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $source $name)).Hash
            if ((Get-FileHash -Algorithm SHA256 -InputStream $stream).Hash -ne $expected) {
                throw "Installed resource differs from tested source $name"
            }
        } finally { $stream.Dispose() }
    }
    Write-Output 'PASS installed Windows resources match MCP, voice adapter and configuration'
    $engine = Join-Path $root 'runtime-freefall\Freefall'
    $voice = Join-Path $root 'voice'
    $modules = Join-Path $root 'modules'
    & $installed -All
    if ((Get-FreefallVersion $engine) -ne '0.6.0' -or !(Test-Voice $voice) -or
        (Get-CommanderVersion $modules) -ne '0.3.9' -or (Get-FileHash -LiteralPath $settings).Hash -ne $before) {
        throw 'Fresh installation or settings failed'
    }
    Write-Output 'PASS portable ZIP, per-user install, all three modules, settings'

    # Exercise the real 0.3.7 package in the same layout as the original installer.
    $programs = if ($env:ProgramW6432) { $env:ProgramW6432 } else { $env:ProgramFiles }
    $node = Resolve-Node
    $npm = Join-Path (Split-Path -Parent $node) 'node_modules\npm\bin\npm-cli.js'
    $archive = Join-Path $temp 'desktop-commander-0.3.7.tgz'
    Save-VerifiedFile 'https://registry.npmjs.org/@wonderwhy-er/desktop-commander/-/desktop-commander-0.3.7.tgz' $archive '1ca1f51604ed3bf06b2b124fa869778eaa69a5ffb03e4291701972bd6664cb4ce1dc5a50e0780f74c1434a22879bb4e39d5a69e64f84b11a372992efd1acb27c'
    [IO.Directory]::Move($modules, (Join-Path $temp 'fresh'))
    $null = [IO.Directory]::CreateDirectory($modules)
    Push-Location -LiteralPath $modules
    try {
        & $node $npm --prefix $modules install --registry=https://registry.npmjs.org/ --ignore-scripts --include=optional --no-audit --no-fund --no-save $archive
        if ($LASTEXITCODE -ne 0) { throw 'Failed to prepare 0.3.7' }
    } finally { Pop-Location }
    & $installed -All
    if ((Get-CommanderVersion $modules) -ne '0.3.7') { throw 'Unexpected npm upgrade' }
    & $installed -UpdateCommander
    & $installed -UpdateCommander
    $copies = @(Get-ChildItem -LiteralPath $root -Filter 'modules-backup-0.3.7-*')
    if ($copies.Count -ne 1 -or (Get-CommanderVersion $copies[0].FullName) -ne '0.3.7' -or
        (Get-CommanderVersion $modules) -ne '0.3.9' -or (Get-FreefallVersion $engine) -ne '0.6.0' -or
        !(Test-Voice $voice) -or (Get-FileHash -LiteralPath $settings).Hash -ne $before) {
        throw 'npm upgrade, backup or settings failed'
    }
    Write-Output 'PASS 0.3.7 preserved, upgraded to 0.3.9, repeat, backup, other modules and settings'
    if ($env:RUNNER_ENVIRONMENT -eq 'github-hosted') {
        & python -I -B -X utf8 (Join-Path $PSScriptRoot 'mcp_windows.py') $node
        if ($LASTEXITCODE -or (Get-FileHash -LiteralPath $settings).Hash -ne $before) {
            throw 'Installed MCP or preferences failed'
        }
    }
} finally {
    [Net.ServicePointManager]::SecurityProtocol = $previousTls
    foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key, $saved[$key]) }
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
}
