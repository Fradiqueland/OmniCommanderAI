#requires -Version 5.1
[CmdletBinding()]
param([switch]$All, [switch]$Freefall, [switch]$Voice, [switch]$Commander,
      [switch]$UpdateCommander, [switch]$UpdateFreefall)

$ErrorActionPreference = 'Stop'
if ($UpdateCommander -or $UpdateFreefall) {
    if ($All -or $Freefall -or $Voice -or $Commander -or ($UpdateCommander -and $UpdateFreefall)) {
        throw 'Usa -UpdateCommander ou -UpdateFreefall isoladamente.'
    }
    $Commander = $UpdateCommander
    $Freefall = $UpdateFreefall
}
if ($All) { $Freefall = $Voice = $Commander = $true }
if (-not ($Freefall -or $Voice -or $Commander)) {
    throw 'Escolhe -All, combina -Freefall, -Voice e -Commander ou atualiza um módulo com -UpdateCommander ou -UpdateFreefall.'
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

function Assert-ModuleFolder([string]$Directory) {
    $attributes = [IO.File]::GetAttributes($Directory)
    if (-not ($attributes -band [IO.FileAttributes]::Directory) -or ($attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'O módulo requer uma pasta local sem redirecionamento.'
    }
}

# Hash UTF-8 lines in ordinal order, one per file, with / separators and LF.
# Inspect each directory before descending, including on Windows PowerShell 5.1.
function Get-ModuleDigest([string]$Directory, [string[]]$Include) {
    Assert-ModuleFolder $Directory
    $base = [IO.DirectoryInfo]::new($Directory)
    $offset = $base.FullName.TrimEnd('\','/').Length + 1
    $pending = [Collections.Generic.Stack[IO.FileSystemInfo]]::new()
    foreach ($item in $base.EnumerateFileSystemInfos()) {
        if (-not $Include -or $item.Name -in $Include) { $pending.Push($item) }
    }
    $files = [Collections.Generic.SortedDictionary[string,string]]::new([StringComparer]::Ordinal)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        while ($pending.Count) {
            $item = $pending.Pop()
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
                throw 'O módulo não pode usar ficheiros ou pastas redirecionados.'
            }
            if ($item -is [IO.DirectoryInfo]) {
                foreach ($child in $item.EnumerateFileSystemInfos()) { $pending.Push($child) }
                continue
            }
            $relative = $item.FullName.Substring($offset).Replace('\','/')
            $stream = $item.OpenRead()
            try { $hash = $sha.ComputeHash($stream) } finally { $stream.Dispose() }
            $files.Add($relative, [BitConverter]::ToString($hash).Replace('-','').ToLowerInvariant())
        }
        $lines = foreach ($entry in $files.GetEnumerator()) {
            $entry.Value + '  ' + $entry.Key + [char]10
        }
        $digest = $sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(($lines -join '')))
        return [BitConverter]::ToString($digest).Replace('-','').ToLowerInvariant()
    } finally { $sha.Dispose() }
}

# Keep backups next to the target, outside temporary cleanup, even if rollback fails.
function Move-PreparedModule([string]$Source, [string]$Target, [string]$BackupVersion) {
    if (-not $BackupVersion) {
        [IO.Directory]::Move($Source, $Target)
        return
    }
    $backup = $Target + '-backup-' + $BackupVersion + '-' + [guid]::NewGuid().ToString('N')
    [IO.Directory]::Move($Target, $backup)
    try {
        [IO.Directory]::Move($Source, $Target)
    } catch {
        try { [IO.Directory]::Move($backup, $Target) }
        catch { throw "Não consegui repor o módulo. A cópia anterior continua em $backup." }
        throw
    }
    Write-Output "Cópia de segurança da versão $BackupVersion em $backup"
}

# Full private runtime trees from the official Windows x64 MSI images.
function Get-FreefallPins {
    return @{
        '0.3.0' = 'b1388294a4bb0951e41fd2a83b25a5d3ba29a398ee907765c4a9b1b8d804a87d'
        '0.3.1' = '00ca8f3fb4c4c3568287d5aae6f388bb3cc8f1ca0077ad48b157e3a6de93e2e1'
        '0.3.2' = 'e75a7e85f624acdde8645473839537ecffba405c2b01a89c0411ef0bf60d237e'
        '0.4.0' = '7e8b9444f97bfe50df5efe054e442001e8e4fe005b7de0651c2c1038634ea075'
        '0.5.0' = '638e656d63e49786a83af141d5248130d386597d3b83a90b698ba3effd667430'
        '0.6.0' = '2ee7fbc99995962343d6d1e7ae37352868de582bf5358285cf37ceea5888e16e'
    }
}

function Get-FreefallVersion([string]$Directory) {
    $digest = Get-ModuleDigest $Directory
    $pins = Get-FreefallPins
    foreach ($version in $pins.Keys) {
        if ($pins[$version] -eq $digest) { return $version }
    }
    throw 'Versão privada do Freefall desconhecida, incompleta ou alterada. Verifica o motor antes de continuar.'
}

function Test-Freefall([string]$Path) {
    foreach ($name in @('bin\freefall-windows.exe','brain\python\python.exe','brain\python\Lib\site-packages\freefall\cli.py')) {
        if (-not (Test-Path -LiteralPath (Join-Path $Path $name) -PathType Leaf)) { return $false }
    }
    return $true
}

function Expand-FreefallImage([string]$msi, [string]$image) {
    # The release is MSI-only. Build a private source image (/a), never run setup (/i).
    $null = [IO.Directory]::CreateDirectory($image)
    $arguments = '/a "{0}" /qn /norestart TARGETDIR="{1}"' -f $msi,$image
    $process = Start-Process -FilePath (Join-Path $env:SystemRoot 'System32\msiexec.exe') -ArgumentList $arguments -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "O Windows Installer não conseguiu extrair o motor visual. Código $($process.ExitCode)." }
    $source = Join-Path $image 'PFiles64\Freefall'
    if (-not (Test-Freefall $source)) {
        $source = Join-Path $image 'Freefall'
        if (-not (Test-Freefall $source)) { throw 'Faltam ficheiros do motor visual na imagem MSI.' }
    }
    return $source
}

function Install-Freefall([switch]$Upgrade) {
    $current = '0.6.0'
    $parent = Join-Path $root 'runtime-freefall'
    $target = Join-Path $parent 'Freefall'
    if (Test-Path -LiteralPath $parent) { Assert-ModuleFolder $parent }
    if (Test-Path -LiteralPath $target) {
        $installed = Get-FreefallVersion $target
        if ($installed -eq $current) {
            Write-Output "O Freefall $current já está preparado."
            return
        }
        if (-not $Upgrade) {
            Write-Warning "Mantive o Freefall $installed. Para atualizar, fecha o OmniCommander e os clientes MCP e usa -UpdateFreefall."
            return
        }
        # Get-FreefallVersion accepts only the pinned images. Never downgrade a newer one.
        if ([version]$installed -ge [version]$current) { throw 'A versão privada é mais recente. Mantive o motor atual.' }
    } elseif ($Upgrade) {
        throw 'Não existe um motor privado para atualizar. Usa -Freefall para preparar o motor ou gere a instalação externa no Freefall.'
    } elseif (Test-Freefall (Join-Path $programs 'Freefall')) {
        Write-Output 'O motor externo será reutilizado. Gere a sua versão no Freefall.'
        return
    }

    Write-Output "A preparar o motor visual Freefall $current…"
    $msi = Join-Path $stage 'Freefall-windows-x64.msi'
    Save-VerifiedFile 'https://github.com/walidboulanouar/freefall/releases/download/v0.6.0/Freefall-windows-x64.msi' $msi '6795e48baee6554bd25886a5c4e91b0bb867da5b51d295b5095bde0b54660b4a'

    $source = Expand-FreefallImage $msi (Join-Path $stage 'ff')
    if ((Get-FreefallVersion $source) -ne $current) { throw "O motor extraído não é o Freefall $current." }
    $null = [IO.Directory]::CreateDirectory($parent)
    Assert-ModuleFolder $parent
    if ($Upgrade) {
        if ((Get-FreefallVersion $target) -ne $installed) { throw 'O motor mudou durante a preparação. Atualização cancelada.' }
        Move-PreparedModule $source $target $installed
    } else {
        Move-PreparedModule $source $target
    }
    Write-Output "Motor visual Freefall $current preparado."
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
    # Check both streaming API names without loading an existing DLL.
    $dll = [IO.File]::ReadAllBytes((Join-Path $Path 'whisper\Release\whisper.dll'))
    $names = [Text.Encoding]::ASCII.GetString($dll)
    return ($names.Contains('whisper_vad_detect_speech_no_reset') -and $names.Contains('whisper_vad_reset_state'))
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

# dist/index.js alone is identical in both releases. Fingerprint package.json
# and all files in dist, using ordinal paths, forward slashes and UTF-8/LF.
function Get-CommanderPins {
    return @{
        '0.3.7' = '3e8d96d5e142d566e961359637a522bcf25e3d786add81ad04b3984257b7d73c'
        '0.3.9' = '84fed60137061dfc6d8a38115d557e24819bd6a088e20e63b3339607198e476e'
    }
}

function Get-CommanderDigest([string]$Directory) {
    $package = $Directory
    foreach ($part in @('', 'node_modules', '@wonderwhy-er', 'desktop-commander')) {
        if ($part) { $package = Join-Path $package $part }
        Assert-ModuleFolder $package
    }
    return Get-ModuleDigest $package @('package.json', 'dist')
}

function Get-CommanderVersion([string]$Directory) {
    $digest = Get-CommanderDigest $Directory
    $pins = Get-CommanderPins
    foreach ($version in $pins.Keys) {
        if ($pins[$version] -eq $digest) { return $version }
    }
    throw 'Versão do Desktop Commander MCP desconhecida ou alterada. Verifica a pasta de módulos.'
}

function Assert-CommanderUpgrade([string]$Target, [string]$Installed) {
    if ($Installed -ne '0.3.7') { throw 'A versão mudou durante a preparação. Atualização cancelada.' }
    if (Get-ChildItem -LiteralPath $Target -Force | Where-Object { $_.Name -ne 'node_modules' }) {
        throw 'A pasta de módulos contém outros ficheiros. Conserva-os antes de atualizar.'
    }
}

function Publish-Commander([string]$Source, [string]$Target, [switch]$Upgrade) {
    if ((Get-CommanderVersion $Source) -ne '0.3.9') { throw 'O pacote preparado não é o Desktop Commander MCP 0.3.9.' }
    if ($Upgrade) {
        # Recheck after npm finishes.
        $installed = Get-CommanderVersion $Target
        Assert-CommanderUpgrade $Target $installed
        Move-PreparedModule $Source $Target $installed
    } else {
        Move-PreparedModule $Source $Target
    }
}

function Install-Commander([switch]$Upgrade) {
    $target = Join-Path $root 'modules'
    if (Test-Path -LiteralPath $target) {
        $installed = Get-CommanderVersion $target
        # Preparing an existing installation must still check or restore Node.js.
        if (-not $Upgrade) { $null = Resolve-Node }
        if ($installed -eq '0.3.9') {
            Write-Output 'O Desktop Commander MCP 0.3.9 já está instalado.'
            return
        }
        if (-not $Upgrade) {
            Write-Warning "Mantive o Desktop Commander MCP $installed. Para atualizar, fecha os clientes MCP e usa -UpdateCommander."
            return
        }
        Assert-CommanderUpgrade $target $installed
    } elseif ($Upgrade) {
        throw 'Não existe um módulo local para atualizar. Usa -Commander para instalar.'
    }
    $node = Resolve-Node
    Write-Warning 'O servidor MCP permite operações em ficheiros e processos. Ao iniciar, pode descarregar o Chrome para criar PDF se não encontrar Chrome ou Chromium.'
    $npm = Join-Path (Split-Path -Parent $node) 'node_modules\npm\bin\npm-cli.js'
    $modules = Join-Path $stage 'modules'
    $null = [IO.Directory]::CreateDirectory($modules)
    $archive = Join-Path $stage 'desktop-commander-0.3.9.tgz'
    Save-VerifiedFile 'https://registry.npmjs.org/@wonderwhy-er/desktop-commander/-/desktop-commander-0.3.9.tgz' $archive '454aa20914d70b109f76792eecfc5a9c0755364739aab97eccbd21748666a0fda309934106898b2377b89b311665e424785151fae6ae15b3d224527c14da926b'
    # Do not run package install hooks, edit external MCP client settings or install globally.
    Push-Location -LiteralPath $modules
    try {
        & $node $npm --prefix $modules install --registry=https://registry.npmjs.org/ --ignore-scripts --include=optional --no-audit --no-fund --no-save $archive
        if ($LASTEXITCODE -ne 0) { throw 'A instalação pelo npm falhou.' }
    } finally { Pop-Location }
    Publish-Commander -Source $modules -Target $target -Upgrade:$Upgrade
    Write-Output 'Desktop Commander MCP 0.3.9 instalado. Reinicia a ligação MCP.'
}

Assert-ModuleFolder $root
$stage = Join-Path $root ('.m-' + [Guid]::NewGuid().ToString('N').Substring(0, 16))
$previousTls = [Net.ServicePointManager]::SecurityProtocol
$null = [IO.Directory]::CreateDirectory($stage)
try {
    [Net.ServicePointManager]::SecurityProtocol = $previousTls -bor [Net.SecurityProtocolType]::Tls12
    if ($Freefall) { Install-Freefall -Upgrade:$UpdateFreefall }
    if ($Voice) { Install-Voice }
    if ($Commander) { Install-Commander -Upgrade:$UpdateCommander }
} finally {
    [Net.ServicePointManager]::SecurityProtocol = $previousTls
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
