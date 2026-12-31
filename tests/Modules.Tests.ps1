#requires -Version 5.1
# No network, npm, changes to the user's profile or system-wide installation.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ModuleFunctions.ps1')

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

    # A fake MSI extractor writes inert fixtures only. No Windows Installer, network
    # or binary execution. The precomputed pins cover all three files in each tree.
    $ffPins = Get-FreefallPins
    if ($ffPins.Count -ne 6 -or @($ffPins.Values | Sort-Object -Unique).Count -ne 6) {
        throw 'Missing or duplicate Freefall fingerprints'
    }
    foreach ($version in '0.3.0','0.3.1','0.3.2','0.4.0','0.5.0','0.6.0') {
        if ($ffPins[$version] -cnotmatch '^[a-f0-9]{64}$') { throw "Missing fingerprint for Freefall $version" }
    }
    function Get-FreefallPins {
        return @{
            '0.3.0' = '0d76dc73d94c47e09d2816780e96f24d147996847dbc248b5923eeb79a476afe'
            '0.3.1' = 'b6bf48411349c43eb4b31f586925f6bc460de2994b0b0991e9b6e0245b3961ac'
            '0.3.2' = '4299d2006fb4fb4c0d0ce661541a9e8f94034d52b8916109a96d3c13851ea303'
            '0.4.0' = '509063e42f408547c2dd86d5811256339d4fac23a14fa6d0ab13d1e3907c0485'
            '0.5.0' = '720b54f108c78e6a11aff81c4fa07af8b09ee4571e12e12e4c6f3f8f28056ea7'
            '0.6.0' = '455adde410d35a361084b18d8bda9be64e4f92ee0b12fc6b6de3cb32a1f193bb'
        }
    }
    function New-FreefallTree($Directory, $Version) {
        $bin = Join-Path $Directory 'bin'
        $py = Join-Path $Directory 'brain/python'
        $lib = Join-Path $py 'Lib/site-packages/freefall'
        $null = [IO.Directory]::CreateDirectory($bin)
        $null = [IO.Directory]::CreateDirectory($lib)
        [IO.File]::WriteAllText((Join-Path $bin 'freefall-windows.exe'), 'test')
        [IO.File]::WriteAllText((Join-Path $py 'python.exe'), 'python')
        [IO.File]::WriteAllText((Join-Path $lib 'cli.py'), $Version)
    }
    $programs = Join-Path $root 'programs'
    $external = Join-Path $programs 'Freefall'
    $parent = Join-Path $root 'runtime-freefall'
    $private = Join-Path $parent 'Freefall'
    $fixture.mode = 'normal'
    function Save-VerifiedFile($Url,$Path,$Digest) {
        if ($Url -ne 'https://github.com/walidboulanouar/freefall/releases/download/v0.6.0/Freefall-windows-x64.msi' -or
            $Path -ne (Join-Path $stage 'Freefall-windows-x64.msi') -or
            $Digest -ne '6795e48baee6554bd25886a5c4e91b0bb867da5b51d295b5095bde0b54660b4a') {
            throw 'Unexpected Freefall source'
        }
        $fixture.downloads++
    }
    function Start-Process($FilePath,$ArgumentList,[switch]$Wait,[switch]$PassThru) {
        $image = Join-Path $stage 'ff'
        $msi = Join-Path $stage 'Freefall-windows-x64.msi'
        if ($FilePath -ne (Join-Path $env:SystemRoot 'System32/msiexec.exe') -or -not $Wait -or -not $PassThru -or
            $ArgumentList -ne ('/a "{0}" /qn /norestart TARGETDIR="{1}"' -f $msi,$image)) { throw 'Unexpected MSI invocation' }
        if ($fixture.mode -eq 'failed') { return @{ ExitCode=1603 } }
        $folder = if ($fixture.mode -eq 'flat') { 'Freefall' } else { 'PFiles64/Freefall' }
        $tree = Join-Path $image $folder
        $version = if ($fixture.mode -eq 'stale') { '0.5.0' } else { '0.6.0' }
        New-FreefallTree $tree $version
        if ($fixture.mode -eq 'bad') { [IO.File]::WriteAllText((Join-Path $tree 'bin/freefall-windows.exe'), 'changed') }
        if ($fixture.mode -eq 'race') { [IO.File]::WriteAllText((Join-Path $private 'user.txt'), 'keep') }
        return @{ ExitCode=0 }
    }
    $originalSystemRoot = $env:SystemRoot
    try {
        if (-not $env:SystemRoot) { $env:SystemRoot = $root }
        Assert-Rejected { Install-Freefall -Upgrade } 'missing private Freefall'
        New-FreefallTree $external '0.3.0'
        Install-Freefall
        Assert-Rejected { Install-Freefall -Upgrade } 'external upgrade'
        if ($fixture.downloads -or (Test-Path -LiteralPath $private) -or (Get-FreefallVersion $external) -ne '0.3.0') {
            throw 'Changed external installation'
        }
        [IO.Directory]::Move($external, (Join-Path $root 'saved-external'))
        $fixture.mode = 'flat'
        Install-Freefall
        Install-Freefall
        Install-Freefall -Upgrade
        if ($fixture.downloads -ne 1 -or (Get-FreefallVersion $private) -ne '0.6.0') { throw 'Freefall initial install or idempotence' }
        [IO.Directory]::Move($private, (Join-Path $root 'saved-private'))
        New-FreefallTree $private '0.3.0'
        Install-Freefall
        $userFile = Join-Path $private 'user.txt'
        [IO.File]::WriteAllText($userFile, 'keep')
        Assert-Rejected { Install-Freefall -Upgrade } 'unknown files'
        if ($fixture.downloads -ne 1 -or [IO.File]::ReadAllText($userFile) -ne 'keep') { throw 'Changed custom runtime' }
        [IO.File]::Delete($userFile)
        foreach ($mode in 'failed','bad','stale','race') {
            $fixture.mode = $mode
            Assert-Rejected { Install-Freefall -Upgrade } $mode
            if ($mode -eq 'race') {
                if ([IO.File]::ReadAllText($userFile) -ne 'keep') { throw 'Lost concurrent change' }
                [IO.File]::Delete($userFile)
            }
            if ((Get-FreefallVersion $private) -ne '0.3.0') { throw 'Lost previous Freefall' }
            Remove-Item -LiteralPath (Join-Path $stage 'ff') -Recurse -Force
        }
        $fixture.mode = 'normal'
        Install-Freefall -Upgrade
        $copies = @(Get-ChildItem -LiteralPath $parent -Filter 'Freefall-backup-0.3.0-*')
        if ($fixture.downloads -ne 6 -or $copies.Count -ne 1 -or (Get-FreefallVersion $copies[0].FullName) -ne '0.3.0' -or
            (Get-FreefallVersion $private) -ne '0.6.0' -or (Get-FileHash -LiteralPath $settings).Hash -ne $before) {
            throw 'Freefall upgrade, backup or settings'
        }
        foreach ($previous in '0.3.1','0.3.2','0.4.0','0.5.0') {
            [IO.Directory]::Move($private, (Join-Path $root "before-$previous"))
            New-FreefallTree $private $previous
            $downloads = $fixture.downloads
            Install-Freefall
            if ($fixture.downloads -ne $downloads -or (Get-FreefallVersion $private) -ne $previous) {
                throw "Unrequested upgrade of $previous"
            }
            Install-Freefall -Upgrade
            Install-Freefall -Upgrade
            $newCopies = @(Get-ChildItem -LiteralPath $parent -Filter "Freefall-backup-$previous-*")
            if ($fixture.downloads -ne ($downloads + 1) -or $newCopies.Count -ne 1 -or
                (Get-FreefallVersion $newCopies[0].FullName) -ne $previous -or
                (Get-FreefallVersion $private) -ne '0.6.0' -or (Get-FileHash -LiteralPath $settings).Hash -ne $before) {
                throw "Freefall $previous upgrade, repeat or settings"
            }
        }
        foreach ($previous in '0.3.0','0.3.1','0.3.2','0.4.0','0.5.0') {
            $saved = @(Get-ChildItem -LiteralPath $parent -Filter "Freefall-backup-$previous-*")
            if ($saved.Count -ne 1 -or (Get-FreefallVersion $saved[0].FullName) -ne $previous) {
                throw "Missing, duplicate or modified backup of $previous"
            }
        }
        [IO.File]::Delete((Join-Path $private 'brain/python/python.exe'))
        Assert-Rejected { Install-Freefall } 'missing Python'
        Write-Output 'PASS Freefall private install, external reuse, integrity, explicit upgrade, backup and settings'
    } finally {
        $env:SystemRoot = $originalSystemRoot
    }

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
