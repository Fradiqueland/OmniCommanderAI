#requires -Version 5.1
# The native loader uses Windows' known local application data folder.
# Run only on a disposable GitHub-hosted Windows runner with no voice profile.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
if ($env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:RUNNER_OS -ne 'Windows' -or
    ![Environment]::Is64BitProcess -or [Environment]::OSVersion.Platform -ne 'Win32NT') {
    throw 'Use the voice_pt option of the Windows x64 workflow.'
}
$local = [Environment]::GetFolderPath('LocalApplicationData')
$voice = Join-Path $local 'OmniCommanderAI\voice'
if ($env:LOCALAPPDATA -ne $local -or (Test-Path -LiteralPath $voice) -or
    (Test-Path -LiteralPath (Join-Path $local 'FreefallVoz'))) {
    throw 'Expected a clean local voice profile on the runner.'
}
. (Join-Path $PSScriptRoot 'ModuleFunctions.ps1')
$temp = Join-Path $env:RUNNER_TEMP ('omni-pt-' + [guid]::NewGuid().ToString('N'))
$package = Join-Path (Split-Path -Parent $PSScriptRoot) 'dist\OmniCommanderAI-0.1.0-win-x64.zip'
$previousTls = [Net.ServicePointManager]::SecurityProtocol
$null = [IO.Directory]::CreateDirectory($temp)
try {
    [Net.ServicePointManager]::SecurityProtocol = $previousTls -bor [Net.SecurityProtocolType]::Tls12
    $portable = Join-Path $temp 'portable'
    Expand-Archive -LiteralPath $package -DestinationPath $portable
    $modules = Join-Path $portable 'scripts\Modules.ps1'
    if ((Get-FileHash -LiteralPath $modules).Hash -ne (Get-FileHash -LiteralPath $scriptPath).Hash) {
        throw 'Unexpected module installer in ZIP'
    }
    & $modules -Voice
    if (!(Test-Voice $voice)) { throw 'Missing Windows voice runtime' }

    # Use Piper in a separate process and disposable venv, never in the product.
    $venv = Join-Path $temp 'venv'
    & python.exe -I -m venv $venv
    if ($LASTEXITCODE) { throw 'Failed to isolate the speech generator' }
    $python = Join-Path $venv 'Scripts\python.exe'
    $lock = Join-Path $PSScriptRoot 'voice-windows.txt'
    & $python -I -m pip --isolated --disable-pip-version-check install --no-cache-dir --only-binary=:all: --index-url https://pypi.org/simple --require-hashes -r $lock
    if ($LASTEXITCODE) { throw 'Failed to verify synthetic speech dependencies' }
    $source = 'https://huggingface.co/rhasspy/piper-voices/resolve/6992629d6fdfcf57cbf19cae34e747a532a390f6/pt/pt_PT/tug%C3%A3o/medium/pt_PT-tug%C3%A3o-medium.onnx'
    Save-VerifiedFile $source (Join-Path $temp 'pt.onnx') 'f90d87efaa88ba0d24018f7e74a0ea3feeddeb407bf46332322a3824e9451219'
    Save-VerifiedFile ($source + '.json') (Join-Path $temp 'pt.onnx.json') '511b014b3baeeb7dabc0c96b35ebdc1a039e9436f6912ec94cd85e6a7a6a533e'
    & $python -I -B -X utf8 (Join-Path $PSScriptRoot 'voice_samples.py') $temp
    if ($LASTEXITCODE) { throw 'Synthetic audio generation failed' }

    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $probe = Join-Path $temp 'VoiceProbe.exe'
    & $compiler /nologo /platform:x64 /optimize+ /codepage:65001 /warnaserror "/out:$probe" (Join-Path $PSScriptRoot 'VoiceProbe.cs')
    if ($LASTEXITCODE) { throw 'Cannot compile the voice probe' }
    # The VAD logs several lines per 32 ms frame. Keep them off the CI console.
    $details = Join-Path $temp 'native.log'
    $arguments = '"{0}" "{1}" "{2}"' -f (Join-Path $portable 'OmniCommanderAI.exe'),$voice,$temp
    $process = Start-Process -FilePath $probe -ArgumentList $arguments -PassThru -Wait -NoNewWindow -RedirectStandardError $details
    if ($process.ExitCode) {
        Get-Content -LiteralPath $details -Tail 20 | Where-Object { $_ -notmatch '^whisper_vad_' }
        throw 'Windows voice checks failed'
    }
} finally {
    [Net.ServicePointManager]::SecurityProtocol = $previousTls
    Remove-Item -LiteralPath $temp -Recurse -Force
    # The clean hosted runner and its test-only voice folder are discarded after the job.
}
