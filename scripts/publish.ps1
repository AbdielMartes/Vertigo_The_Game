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

$lockPath = $null
$staging = $null
Push-Location -LiteralPath $root
try {
    $sdk = & dotnet --version
    if ($LASTEXITCODE -ne 0 -or $sdk -notmatch '^11\.0\.1[0-9]{2}$' -or $sdk -eq '11.0.100') {
        throw 'Install .NET SDK 11.0.101 or a later patch in the 11.0.1xx band.'
    }
    Write-Host "Publishing with .NET SDK $sdk"
    $parent = Join-Path $root "publish/$Application"
    $destination = Join-Path $parent $Runtime
    [void][IO.Directory]::CreateDirectory($parent)
    # Serialize restores and builds across both scripts and all runtimes.
    $lock = New-Item -ItemType Directory -Path (Join-Path $root 'publish/.lock')
    $lockPath = $lock.FullName
    if (Test-Path -LiteralPath $destination) {
        throw 'Destination already exists; move it before publishing.'
    }

    $staging = Join-Path $parent ".$Runtime.$([Guid]::NewGuid().ToString('N'))"
    [void][IO.Directory]::CreateDirectory($staging)
    $publishArguments = @(
        'publish', (Join-Path $root $project), '-c', 'Release', '-r', $Runtime,
        '--self-contained', 'true', '-p:PublishTrimmed=false', '-p:PublishSingleFile=false',
        '-p:PublishAot=false', '-p:TargetLatestRuntimePatch=true',
        '-p:DebugType=None', '-p:DebugSymbols=false', '-o', $staging
    )
    & dotnet @publishArguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }
    if (-not (Test-Path -LiteralPath (Join-Path $staging $executable) -PathType Leaf)) {
        throw 'Published executable is missing.'
    }

    Get-ChildItem -LiteralPath $staging -Recurse -File -Filter '*.pdb' |
        Remove-Item
    $assets = Join-Path (Split-Path -Parent (Join-Path $root $project)) 'obj/project.assets.json'
    & dotnet run --file (Join-Path $root 'scripts/prepare-package.cs') -- $Application $Runtime $staging $assets
    if ($LASTEXITCODE -ne 0) {
        throw "Package verification failed with exit code $LASTEXITCODE."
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
        if ($null -ne $lockPath) {
            [IO.Directory]::Delete($lockPath)
        }
        Pop-Location
    }
}
