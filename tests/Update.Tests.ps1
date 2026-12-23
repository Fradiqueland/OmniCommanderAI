#requires -Version 5.1
# No network, certificates, real profiles, shortcuts, installed application or downloads.
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('Omni fixture ' + [guid]::NewGuid().ToString('N'))
$source = Join-Path (Split-Path -Parent $PSScriptRoot) 'scripts'
$profilePath = $env:LOCALAPPDATA
$originalTls = [Net.ServicePointManager]::SecurityProtocol
$encoding = [Console]::OutputEncoding
$fixture = @{ tests=0; tag='v0.1.0'; scenario='normal' }

function New-Fixture([string]$Version, [string]$Destination) {
    $code = '[assembly: System.Reflection.AssemblyVersion("' + $Version + '")] public class App { public static int Main() { return 0; } }'
    $null = [IO.Directory]::CreateDirectory((Split-Path -Parent $Destination))
    if ($PSVersionTable.PSVersion.Major -eq 5) {
        $compiler = New-Object Microsoft.CSharp.CSharpCodeProvider
        $options = New-Object System.CodeDom.Compiler.CompilerParameters
        $options.GenerateExecutable = $true
        $options.OutputAssembly = $Destination
        try {
            $result = $compiler.CompileAssemblyFromSource($options, [string[]]@($code))
            if ($result.Errors.HasErrors) { throw ($result.Errors | Out-String) }
        } finally { $compiler.Dispose() }
    } else {
        $tree = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code)
        $ref = [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile([object].Assembly.Location)
        $comp = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('OmniCommanderAI', [Microsoft.CodeAnalysis.SyntaxTree[]]@($tree), [Microsoft.CodeAnalysis.MetadataReference[]]@($ref))
        $out = [IO.File]::Create($Destination)
        try {
            $result = $comp.Emit($out)
            if (!$result.Success) { throw ($result.Diagnostics | Out-String) }
        } finally { $out.Dispose() }
    }
}

# PowerShell resolves these doubles only in this test and its child scopes.
function Invoke-RestMethod {
    $asset = @{ name='OmniCommanderAI.exe'; size=(Get-Item -LiteralPath $fresh).Length }
    return @{ tag_name=$fixture.tag; assets=@($asset); prerelease=$false; draft=$false }
}
function Invoke-WebRequest {
    param($Uri,$OutFile,$TimeoutSec,$UserAgent,[switch]$UseBasicParsing)
    if ($Uri -cne "https://github.com/owner/repo/releases/download/$($fixture.tag)/OmniCommanderAI.exe") {
        throw 'Unexpected asset URL'
    }
    Copy-Item -LiteralPath $fresh -Destination $OutFile
}
function Get-AuthenticodeSignature([string]$LiteralPath) {
    $cert = 'A'
    if ($fixture.scenario -eq 'changed' -and $LiteralPath.Contains('.stage-')) { $cert='B' }
    if ($fixture.scenario -eq 'unsigned') { return @{ Status='NotSigned' } }
    return @{ Status='Valid'; SignerCertificate=@{ Thumbprint=$cert } }
}
function Start-Process {
    param($FilePath,$ArgumentList,$WorkingDirectory,[switch]$PassThru)
    if ($ArgumentList -ne '--self-test' -or !(Test-Path -LiteralPath $FilePath)) { throw 'Unexpected process' }
    $fixture.tests++
    $proc = [pscustomobject]@{ ExitCode=0 }
    if ($fixture.scenario -eq 'fail-before' -or ($fixture.scenario -eq 'fail-after' -and $fixture.tests -eq 2)) {
        $proc.ExitCode=1
    }
    $proc | Add-Member -MemberType ScriptMethod -Name WaitForExit -Value { return $true }
    return $proc
}

function Check-Update($Code, $ExpectedTests, $Scenario='normal', [switch]$Apply, $Version='0.1.0.0') {
    $fixture.tests=0
    $fixture.scenario=$Scenario
    $message = & $update -Repository 'owner/repo' -Apply:$Apply
    if ($LASTEXITCODE -ne $Code -or $fixture.tests -ne $ExpectedTests) {
        throw "Unexpected result for $Scenario ($LASTEXITCODE, $($fixture.tests) tests) $message"
    }
    if ([Reflection.AssemblyName]::GetAssemblyName($installed).Version.ToString() -ne $Version) {
        throw "Unexpected installed version after $Scenario"
    }
}

try {
    $env:LOCALAPPDATA = $root
    $settings = Join-Path $root 'OmniCommanderAI/preferences.json'
    $null = [IO.Directory]::CreateDirectory((Split-Path -Parent $settings))
    [IO.File]::WriteAllText($settings, '{"Pause":2,"Extra":"preservar"}')
    $before = (Get-FileHash -LiteralPath $settings).Hash
    $package = Join-Path $root 'package'
    $fresh = Join-Path $root 'new/OmniCommanderAI.exe'
    New-Fixture '0.1.0.0' (Join-Path $package 'OmniCommanderAI.exe')
    New-Fixture '0.2.0.0' $fresh
    Copy-Item -LiteralPath $source -Destination $package -Recurse
    & (Join-Path $package 'scripts/Install.ps1') -NoStartMenu
    $app = Join-Path $root 'OmniCommanderAI/app'
    $installed = Join-Path $app 'OmniCommanderAI.exe'
    $update = Join-Path $app 'scripts/Update.ps1'
    if ($fixture.tests -ne 1 -or !(Test-Path -LiteralPath (Join-Path $app 'scripts/Modules.ps1'))) {
        throw 'Incomplete installation'
    }
    if ((Get-FileHash -LiteralPath $settings).Hash -ne $before) { throw 'Installer changed settings' }
    Check-Update 0 0
    $fixture.tag='v0.1.1-rc'
    Check-Update 1 0
    $fixture.tag='v0.2.0'
    Check-Update 2 0
    Check-Update 1 0 unsigned -Apply
    Check-Update 1 0 changed -Apply
    $fixture.tag='v0.2.1'
    Check-Update 1 0 -Apply
    $fixture.tag='v0.2.0'
    Check-Update 1 1 fail-before -Apply
    Check-Update 1 2 fail-after -Apply
    Check-Update 0 2 -Apply -Version '0.2.0.0'
    Check-Update 0 0 -Apply -Version '0.2.0.0'
    $previous = Join-Path $app 'OmniCommanderAI.previous.exe'
    if ([Reflection.AssemblyName]::GetAssemblyName($previous).Version.ToString() -ne '0.1.0.0') {
        throw 'Missing backup'
    }
    if ((Get-FileHash -LiteralPath $settings).Hash -ne $before) { throw 'Update changed settings' }
    Write-Output 'PASS installer, 10 update scenarios and settings preservation'
} finally {
    $env:LOCALAPPDATA = $profilePath
    [Net.ServicePointManager]::SecurityProtocol = $originalTls
    [Console]::OutputEncoding = $encoding
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
exit 0
