#requires -Version 5.1
# No network, npm, changes to the user's profile or system-wide installation.
$ErrorActionPreference = 'Stop'
$scriptPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'scripts/Modules.ps1'
$tokens = $errors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($scriptPath, [ref]$tokens, [ref]$errors)
if ($errors.Count) { throw ($errors | Out-String) }
# Import the implementation without running the Windows bootstrap or the installer.
foreach ($item in $ast.EndBlock.Statements) {
    if ($item -is [Management.Automation.Language.FunctionDefinitionAst]) {
        . ([scriptblock]::Create($item.Extent.Text))
    }
}

$official = Get-CommanderPins
if ($official.Count -ne 2 -or $official['0.3.7'] -eq $official['0.3.9'] -or
    $official['0.3.7'] -notmatch '^[a-f0-9]{64}$' -or $official['0.3.9'] -notmatch '^[a-f0-9]{64}$') {
    throw 'Missing release fingerprints'
}
# Independently computed fixtures. The two entry points have identical bytes,
# as do the two official releases. Case-sensitive sorting must put Z before i.
function Get-CommanderPins {
    return @{
        '0.3.7' = 'b7d33e2564a20c874e1313dcd559463063f5778ad61ec57900138832972799cf'
        '0.3.9' = '03726a4511ae369e95c166b745fdd56017671e5a572502c96586140e4d059264'
    }
}
$fixture = @{ nodeChecks=0; downloads=0 }
function Resolve-Node { $fixture.nodeChecks++; return 'fixture' }
function Save-VerifiedFile { $fixture.downloads++; throw 'Unexpected download' }

function New-ModuleTree($Directory, $Version) {
    $dir = Join-Path $Directory 'node_modules/@wonderwhy-er/desktop-commander'
    $null = [IO.Directory]::CreateDirectory((Join-Path $dir 'dist/sub'))
    [IO.File]::WriteAllText((Join-Path $dir 'package.json'), '{"version":"' + $Version + '"}')
    [IO.File]::WriteAllText((Join-Path $dir 'dist/index.js'), 'same')
    [IO.File]::WriteAllText((Join-Path $dir 'dist/sub/remote.js'), $Version)
    [IO.File]::WriteAllText((Join-Path $dir 'dist/Z-file.js'), 'constant')
}
function Assert-Version($Directory, $Version) {
    if ((Get-CommanderVersion $Directory) -ne $Version) { throw "Wrong version, expected $Version" }
}
function Assert-Rejected([scriptblock]$Action, $Label) {
    try { & $Action } catch { return }
    throw "Expected rejection of $Label"
}

$root = Join-Path ([IO.Path]::GetTempPath()) ('Omni modules ' + [guid]::NewGuid().ToString('N'))
$target = Join-Path $root 'modules'
$stage = Join-Path $root 'stage'
$next = Join-Path $stage 'modules'
$settings = Join-Path $root 'preferences.json'
try {
    $null = [IO.Directory]::CreateDirectory($root)
    [IO.File]::WriteAllText($settings, '{"Pause":2,"Automatic":false}')
    $before = (Get-FileHash -LiteralPath $settings).Hash
    Assert-Rejected { Install-Commander -Upgrade } 'upgrade without a module'
    New-ModuleTree $next '0.3.9'
    Publish-Commander $next $target
    Assert-Version $target '0.3.9'
    Install-Commander -Upgrade
    if ($fixture.nodeChecks -ne 0) { throw 'Already current upgrade required Node' }

    [IO.Directory]::Move($target, $next)
    New-ModuleTree $target '0.3.7'
    Install-Commander
    Assert-Version $target '0.3.7'
    if ($fixture.nodeChecks -ne 1) { throw 'Preparing an existing module must verify Node' }
    $custom = Join-Path $target 'custom.txt'
    [IO.File]::WriteAllText($custom, 'keep')
    Assert-Rejected { Install-Commander -Upgrade } 'custom folder'
    if ([IO.File]::ReadAllText($custom) -ne 'keep') { throw 'Unexpected change to user data' }
    [IO.File]::Delete($custom)

    $remote = Join-Path $next 'node_modules/@wonderwhy-er/desktop-commander/dist/sub/remote.js'
    [IO.File]::WriteAllText($remote, 'modified')
    Assert-Rejected { Publish-Commander $next $target -Upgrade } 'modified JavaScript'
    [IO.File]::Delete($remote)
    Assert-Rejected { Publish-Commander $next $target -Upgrade } 'missing JavaScript'
    [IO.File]::WriteAllText($remote, '0.3.9')
    $unexpected = Join-Path (Split-Path -Parent $remote) 'extra.js'
    [IO.File]::WriteAllText($unexpected, 'extra')
    Assert-Rejected { Publish-Commander $next $target -Upgrade } 'extra JavaScript'
    [IO.File]::Delete($unexpected)
    Assert-Version $target '0.3.7'

    # Move the prepared source out of reach with the old directory. The second
    # rename must fail, and the original folder and its contents must return.
    $nested = Join-Path $target 'node_modules/staged'
    [IO.Directory]::Move($next, $nested)
    Assert-Rejected { Publish-Commander $nested $target -Upgrade } 'failed promotion'
    Assert-Version $target '0.3.7'
    Assert-Version $nested '0.3.9'
    if (Get-ChildItem -LiteralPath $root -Filter 'modules-backup-*') { throw 'Rollback failed' }
    [IO.Directory]::Move($nested, $next)

    Publish-Commander $next $target -Upgrade
    Assert-Version $target '0.3.9'
    $copies = @(Get-ChildItem -LiteralPath $root -Filter 'modules-backup-0.3.7-*')
    if ($copies.Count -ne 1) { throw 'Missing or duplicate backup' }
    Assert-Version $copies[0].FullName '0.3.7'
    New-ModuleTree $next '0.3.9'
    Assert-Rejected { Publish-Commander $next $target -Upgrade } 'concurrent version change'
    Assert-Version $target '0.3.9'
    if ($fixture.downloads -or (Get-FileHash -LiteralPath $settings).Hash -ne $before) {
        throw 'Unexpected download or settings change'
    }
    Write-Output 'PASS module verification, explicit upgrade, rollback, backup and settings'

    # These are text fixtures only. Test-Voice must never load or execute them.
    $voice = Join-Path $root 'voice'
    $release = Join-Path $voice 'whisper/Release'
    $null = [IO.Directory]::CreateDirectory($release)
    foreach ($model in 'ggml-base.bin', 'ggml-silero-v5.1.2.bin') {
        [IO.File]::WriteAllText((Join-Path $voice $model), 'fixture')
    }
    foreach ($name in 'whisper-cli.exe', 'ggml.dll', 'ggml-base.dll') {
        [IO.File]::WriteAllText((Join-Path $release $name), 'fixture')
    }
    $dll = Join-Path $release 'whisper.dll'
    $detect = 'whisper_vad_detect_speech_no_reset'
    $reset = 'whisper_vad_reset_state'
    foreach ($one in $detect, $reset) {
        [IO.File]::WriteAllText($dll, $one)
        if (Test-Voice $voice) { throw 'Accepted incomplete streaming VAD' }
    }
    [IO.File]::WriteAllText($dll, $detect + [char]0 + $reset)
    if (-not (Test-Voice $voice)) { throw 'Expected both streaming VAD functions' }
    Write-Output 'PASS voice module compatibility'
} finally {
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
