[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('client', 'server')][string]$Application,
    [Parameter(Mandatory = $true)]
    [ValidateSet('win-x64', 'win-arm64', 'osx-x64', 'osx-arm64')][string]$Runtime
)

$ErrorActionPreference = 'Stop'
$Application = $Application.ToLowerInvariant()
$Runtime = $Runtime.ToLowerInvariant()
$root = Split-Path -Parent $PSScriptRoot
if ($Application -eq 'client') {
    $project = 'src/Client/Vertigo.Client.UI/Vertigo.Client.UI.csproj'
    $executable = 'Vertigo.Client.UI'
} else {
    $project = 'src/Server/Vertigo.Server.Host/Vertigo.Server.Host.csproj'
    $executable = 'Vertigo.Server.Host'
}
if ($Runtime.StartsWith('win-')) {
    $executable += '.exe'
}

$parent = Join-Path $root "publish/$Application"
$destination = Join-Path $parent $Runtime
$lockPath = Join-Path $root "publish/.lock"
[void][IO.Directory]::CreateDirectory($parent)
# Serialize restores and builds across both scripts and all runtimes.
New-Item -ItemType Directory -Path $lockPath | Out-Null
$staging = $null
try {
    if (Test-Path -LiteralPath $destination) {
        throw 'Destination already exists; move it before publishing.'
    }

    $staging = Join-Path $parent ".$Runtime.$([Guid]::NewGuid().ToString('N'))"
    [void][IO.Directory]::CreateDirectory($staging)
    $publishArguments = @(
        'publish', (Join-Path $root $project), '-c', 'Release', '-r', $Runtime,
        '--self-contained', 'true', '-p:PublishTrimmed=false', '-p:PublishSingleFile=false',
        '-p:PublishAot=false', '-p:DebugType=None', '-p:DebugSymbols=false', '-o', $staging
    )
    Push-Location -LiteralPath $root
    try {
        & dotnet @publishArguments
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet publish failed with exit code $LASTEXITCODE."
        }
    } finally {
        Pop-Location
    }
    if (-not (Test-Path -LiteralPath (Join-Path $staging $executable) -PathType Leaf)) {
        throw 'Published executable is missing.'
    }

    Get-ChildItem -LiteralPath $staging -Recurse -File -Filter '*.pdb' |
        Remove-Item
    Copy-Item -LiteralPath (Join-Path $root "docs/deployment/$Application.md") (Join-Path $staging 'README.md')
    if ($Application -eq 'server') {
        $certificates = Join-Path $root 'src/Server/Vertigo.Server.Host/Transport/Certificates'
        Copy-Item -LiteralPath (Join-Path $root 'docs/deployment/transfer.md') (Join-Path $staging 'TRANSFER.md')
        Copy-Item -LiteralPath (Join-Path $root 'docs/deployment/appsettings.example.json') $staging
        Copy-Item -LiteralPath (Join-Path $certificates 'README.md') (Join-Path $staging 'CERTIFICATES.md')
        Copy-Item -LiteralPath (Join-Path $certificates 'openssl.cnf') $staging
    }

    [IO.Directory]::Move($staging, $destination)
    $staging = $null
    Write-Host "Published to $destination"
    if ($Application -eq 'client') {
        Write-Host 'Provision the verified public CA before distribution.'
    }
} finally {
    try {
        if ($null -ne $staging -and (Test-Path -LiteralPath $staging)) {
            Remove-Item -LiteralPath $staging -Recurse -Force
        }
    } finally {
        [IO.Directory]::Delete($lockPath)
    }
}
