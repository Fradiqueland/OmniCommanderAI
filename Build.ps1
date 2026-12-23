#requires -Version 5.1
[CmdletBinding()]
param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$cs = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$null = New-Item -ItemType Directory -Force -Path out
$files = @(Get-ChildItem -LiteralPath src -File -Filter '*.cs' | ForEach-Object { $_.FullName })
$exe = Join-Path $PSScriptRoot 'out\OmniCommanderAI.exe'
& $cs /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /warn:4 /win32icon:assets\omni.ico /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /resource:engine\ligacao.py,ligacao.py /resource:engine\servidor.py,servidor.py /resource:engine\voz.toml,voz.toml "/out:$exe" @files
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
Copy-Item -LiteralPath scripts -Destination out -Recurse -Force
$testProc = Start-Process -FilePath $exe -ArgumentList '--self-test' -PassThru -Wait
if ($testProc.ExitCode -ne 0) { throw 'Core tests failed' }
if ($Test) {
    $python = (Get-Command python.exe -CommandType Application).Source
    & $python tests\gateway.py $exe
    if ($LASTEXITCODE -ne 0) {throw 'MCP tests failed'}
    & $python tests\local_http.py $exe
    if ($LASTEXITCODE -ne 0) {throw 'HTTP tests failed'}
    & .\tests\Update.Tests.ps1
    & .\tests\Modules.Tests.ps1
}
foreach ($name in 'README.md','NOTICE.md','docs') {
    if (Test-Path -LiteralPath $name) { Copy-Item -LiteralPath $name -Destination out -Recurse -Force }
}
$null = New-Item -ItemType Directory -Force -Path out\assets
Copy-Item -LiteralPath 'assets\preview.png' -Destination 'out\assets' -Force
$null = New-Item -ItemType Directory -Force -Path dist
$zip = 'dist\OmniCommanderAI-0.1.0-win-x64.zip'
$release = @('out\OmniCommanderAI.exe','out\scripts','out\docs','out\assets','out\README.md','out\NOTICE.md') | Where-Object {Test-Path -LiteralPath $_}
Compress-Archive -LiteralPath $release -DestinationPath $zip -Force
Get-Item -LiteralPath $exe,$zip | Select-Object Name,Length
Get-FileHash -LiteralPath $exe,$zip -Algorithm SHA256 | Select-Object -ExpandProperty Hash
