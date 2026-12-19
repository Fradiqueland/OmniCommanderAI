#requires -Version 5.1
[CmdletBinding()]
param([switch]$All, [switch]$Freefall, [switch]$Voice, [switch]$Commander)

$ErrorActionPreference = 'Stop'
if ($All) { $Freefall = $Voice = $Commander = $true }
if (-not ($Freefall -or $Voice -or $Commander)) {
    throw 'Escolhe -All ou combina -Freefall, -Voice e -Commander.'
}
if ([Environment]::OSVersion.Platform -ne 'Win32NT' -or -not [Environment]::Is64BitOperatingSystem) {
    throw 'Os módulos requerem o Windows x64.'
}

$programs = if ($env:ProgramW6432) { $env:ProgramW6432 } else { $env:ProgramFiles }
$root = Join-Path $env:LOCALAPPDATA 'OmniCommanderAI'
$null = [IO.Directory]::CreateDirectory($root)

function Save-VerifiedFile([string]$Url, [string]$Path, [string]$Digest) {
    $algorithm = if ($Digest.Length -eq 128) { 'SHA512' } else { 'SHA256' }
    $client = New-Object Net.WebClient
    try {
        $client.Headers['User-Agent'] = 'OmniCommanderAI/0.1.0'
        $client.DownloadFile($Url, $Path)
    } finally { $client.Dispose() }
    if ((Get-FileHash -LiteralPath $Path -Algorithm $algorithm).Hash -ne $Digest) {
        throw "Falha de integridade em $([IO.Path]::GetFileName($Path)). Instalação cancelada."
    }
}

function Test-Freefall([string]$Path) {
    foreach ($name in @('bin\freefall-windows.exe','brain\python\python.exe','brain\python\Lib\site-packages\freefall\cli.py')) {
        if (-not (Test-Path -LiteralPath (Join-Path $Path $name) -PathType Leaf)) { return $false }
    }
    return $true
}

function Install-Freefall {
    $target = Join-Path $root 'runtime-freefall\Freefall'
    if (Test-Freefall $target) { Write-Output 'O motor visual local já existe.'; return }
    if (Test-Path -LiteralPath $target) { throw "Motor visual incompleto. Verifica $target antes de repetir." }
    if (Test-Freefall (Join-Path $programs 'Freefall')) {
        Write-Output 'O motor Freefall existente será reutilizado.'
        return
    }

    Write-Output 'A preparar o motor visual Freefall 0.3.0…'
    $msi = Join-Path $stage 'Freefall-windows-x64.msi'
    Save-VerifiedFile 'https://github.com/walidboulanouar/freefall/releases/download/v0.3.0/Freefall-windows-x64.msi' $msi '3d8e58fe9de50db96f83176f8855cac56ed002b3a0c885660820832f03c96da9'

    # The release is MSI-only. Build a private source image (/a), never run setup (/i).
    $image = Join-Path $stage 'ff'
    $null = [IO.Directory]::CreateDirectory($image)
    $arguments = '/a "{0}" /qn /norestart TARGETDIR="{1}"' -f $msi,$image
    $process = Start-Process -FilePath (Join-Path $env:SystemRoot 'System32\msiexec.exe') -ArgumentList $arguments -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "O Windows Installer não conseguiu extrair o motor visual. Código $($process.ExitCode)." }
    $source = Join-Path $image 'PFiles64\Freefall'
    if (-not (Test-Freefall $source)) {
        $source = Join-Path $image 'Freefall'
        if (-not (Test-Freefall $source)) { throw 'Faltam ficheiros do motor visual na imagem MSI.' }
    }
    $null = [IO.Directory]::CreateDirectory((Split-Path -Parent $target))
    [IO.Directory]::Move($source, $target)
    Write-Output 'Motor visual local preparado.'
}

function Test-Node([string]$Path) {
    if ($Path -notmatch '^[A-Za-z]:\\' -or -not (Test-Path -LiteralPath $Path -PathType Leaf)) { return $false }
    $npmPath = Join-Path (Split-Path -Parent $Path) 'node_modules\npm\bin\npm-cli.js'
    if (-not (Test-Path -LiteralPath $npmPath -PathType Leaf)) { return $false }
    $version = & $Path -p 'process.versions.node'
    return ($LASTEXITCODE -eq 0 -and [version]$version -ge [version]'22.12.0')
}

function Resolve-Node {
    if ($env:OMNI_NODE) {
        if (-not (Test-Node $env:OMNI_NODE)) { throw 'OMNI_NODE deve apontar para uma instalação local do Node.js 22.12 ou superior com npm.' }
        return $env:OMNI_NODE
    }
    $target = Join-Path $root 'node'
    $private = Join-Path $target 'node.exe'
    if (Test-Node $private) { return $private }
    if (Test-Path -LiteralPath $target) { throw "Pasta do Node.js incompleta ou incompatível. Verifica $target antes de repetir." }
    $systemNode = Join-Path $programs 'nodejs\node.exe'
    if (Test-Node $systemNode) { return $systemNode }

    Write-Host 'A preparar o Node.js portátil para o servidor MCP…'
    $zip = Join-Path $stage 'node.zip'
    Save-VerifiedFile 'https://nodejs.org/dist/v24.24.0/node-v24.24.0-win-x64.zip' $zip '97cde0e6f2bfc44422cdb37ea507ca06f257b8bd70852ee532d44684e46561fc'
    $unpack = Join-Path $stage 'node'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($zip, $unpack)
    $source = Join-Path $unpack 'node-v24.24.0-win-x64'
    if (-not (Test-Node (Join-Path $source 'node.exe'))) { throw 'Falha ao validar o Node.js portátil.' }
    [IO.Directory]::Move($source, $target)
    return $private
}

function Test-Voice([string]$Path) {
    foreach ($name in @('ggml-base.bin', 'ggml-silero-v5.1.2.bin', 'whisper\Release\whisper-cli.exe',
                       'whisper\Release\ggml.dll', 'whisper\Release\ggml-base.dll', 'whisper\Release\whisper.dll')) {
        if (-not (Test-Path -LiteralPath (Join-Path $Path $name) -PathType Leaf)) { return $false }
    }
    # Earlier whisper.cpp releases have the same filenames but no streaming VAD export.
    $dll = [IO.File]::ReadAllBytes((Join-Path $Path 'whisper\Release\whisper.dll'))
    return [Text.Encoding]::ASCII.GetString($dll).Contains('whisper_vad_detect_speech_no_reset')
}

function Install-Voice {
    $target = Join-Path $root 'voice'
    if (Test-Voice $target) { Write-Output 'O módulo de voz já existe.'; return }
    if (Test-Path -LiteralPath $target) { throw "Pasta de voz incompleta. Verifica $target antes de repetir." }
    if (Test-Voice (Join-Path $env:LOCALAPPDATA 'FreefallVoz')) {
        Write-Output 'Os ficheiros locais de voz do Freefall Voz serão reutilizados.'
        return
    }

    $voiceDir = Join-Path $stage 'voice'
    $release = Join-Path $voiceDir 'whisper\Release'
    $null = [IO.Directory]::CreateDirectory($release)
    Write-Output 'A obter whisper.cpp e os modelos de voz locais…'
    $zip = Join-Path $stage 'whisper.zip'
    Save-VerifiedFile 'https://github.com/ggml-org/whisper.cpp/releases/download/v1.9.2/whisper-bin-x64.zip' $zip '49dcc16de826f20bd53d44f947a1ae49dfa81f86cad67a64d80820cb192d674a'
    $unpack = Join-Path $stage 'unpack'
    Expand-Archive -LiteralPath $zip -DestinationPath $unpack
    $source = Join-Path $unpack 'Release'
    Get-ChildItem -LiteralPath $source -File | Where-Object {
        $_.Name -in @('whisper-cli.exe','whisper.dll') -or $_.Name -like 'ggml*.dll'
    } | Copy-Item -Destination $release

    Save-VerifiedFile 'https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-base.bin' (Join-Path $voiceDir 'ggml-base.bin') '60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe'
    Save-VerifiedFile 'https://huggingface.co/ggml-org/whisper-vad/resolve/9ffd54a1e1ee413ddf265af9913beaf518d1639b/ggml-silero-v5.1.2.bin' (Join-Path $voiceDir 'ggml-silero-v5.1.2.bin') '29940d98d42b91fbd05ce489f3ecf7c72f0a42f027e4875919a28fb4c04ea2cf'
    if (-not (Test-Voice $voiceDir)) { throw 'Faltam componentes de voz.' }
    [IO.Directory]::Move($voiceDir, $target)
    Write-Output 'Módulo de voz instalado. Volta a abrir o OmniCommander AI.'
}

function Install-Commander {
    $target = Join-Path $root 'modules'
    $node = Resolve-Node
    $index = 'node_modules\@wonderwhy-er\desktop-commander\dist\index.js'
    if (Test-Path -LiteralPath (Join-Path $target $index) -PathType Leaf) {
        Write-Output 'Já existe uma instalação local do Desktop Commander MCP.'
        return
    }
    if (Test-Path -LiteralPath $target) { throw "Pasta de módulos existente. Verifica $target antes de repetir." }
    Write-Warning 'O servidor MCP permite operações em ficheiros e processos. Ao iniciar, pode descarregar o Chrome para criar PDF se não encontrar Chrome ou Chromium.'
    $npm = Join-Path (Split-Path -Parent $node) 'node_modules\npm\bin\npm-cli.js'

    $modules = Join-Path $stage 'modules'
    $null = [IO.Directory]::CreateDirectory($modules)
    $archive = Join-Path $stage 'desktop-commander-0.3.7.tgz'
    Save-VerifiedFile 'https://registry.npmjs.org/@wonderwhy-er/desktop-commander/-/desktop-commander-0.3.7.tgz' $archive '1ca1f51604ed3bf06b2b124fa869778eaa69a5ffb03e4291701972bd6664cb4ce1dc5a50e0780f74c1434a22879bb4e39d5a69e64f84b11a372992efd1acb27c'
    # Do not run package install hooks, edit external MCP client settings or install globally.
    Push-Location -LiteralPath $modules
    try {
        & $node $npm --prefix $modules install --registry=https://registry.npmjs.org/ --ignore-scripts --include=optional --no-audit --no-fund --no-save $archive
        if ($LASTEXITCODE -ne 0) { throw 'A instalação pelo npm falhou.' }
    } finally { Pop-Location }
    $entry = Join-Path $modules $index
    if ((Get-FileHash -LiteralPath $entry -Algorithm SHA256).Hash -ne '7e58b9d5d64732ff8cd77cd477de30751feb6b59bc2353dfaa78825f015b2f2b') {
        throw 'O ficheiro de arranque do pacote não corresponde à versão verificada.'
    }
    [IO.Directory]::Move($modules, $target)
    Write-Output 'Desktop Commander MCP 0.3.7 instalado. Reinicia a ligação MCP.'
}

$stage = Join-Path $root ('.m-' + [Guid]::NewGuid().ToString('N').Substring(0, 16))
$previousTls = [Net.ServicePointManager]::SecurityProtocol
$null = [IO.Directory]::CreateDirectory($stage)
try {
    [Net.ServicePointManager]::SecurityProtocol = $previousTls -bor [Net.SecurityProtocolType]::Tls12
    if ($Freefall) { Install-Freefall }
    if ($Voice) { Install-Voice }
    if ($Commander) { Install-Commander }
} finally {
    [Net.ServicePointManager]::SecurityProtocol = $previousTls
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
