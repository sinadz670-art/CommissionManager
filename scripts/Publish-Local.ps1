param([string]$Dotnet = 'dotnet', [string]$InnoCompiler = 'ISCC', [switch]$NoRestore, [string]$PublishedSource)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$distribution = Join-Path $root 'artifacts/distribution/english'
$published = Join-Path $distribution 'app'
$project = Join-Path $root 'src/CommissionManager.App/CommissionManager.App.csproj'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
New-Item -ItemType Directory -Force -Path $distribution | Out-Null
$stage = Join-Path $distribution ('staging-' + [guid]::NewGuid().ToString('N'))
if ($PublishedSource) {
    $source = (Resolve-Path -LiteralPath $PublishedSource).Path
    if (!(Test-Path -LiteralPath (Join-Path $source 'CommissionManager.App.exe'))) {
        throw 'The selected source is not a published International Edition.'
    }
    Copy-Item -LiteralPath $source -Destination $stage -Recurse
} else {
    [string[]]$options = if ($NoRestore) { @('--no-restore') } else { @('-p:RestoreLockedMode=true') }
    & $Dotnet publish $project -c Release -r win-x64 --self-contained true @options -p:DebugType=none -p:DebugSymbols=false -o $stage
    if ($LASTEXITCODE -or !(Test-Path -LiteralPath (Join-Path $stage 'CommissionManager.App.exe'))) { throw 'International publish failed.' }
    $cache = & $Dotnet msbuild $project -nologo -getProperty:NuGetPackageRoot
    if ($LASTEXITCODE -or !$cache) { throw 'Could not locate package notices.' }
    & (Join-Path $PSScriptRoot 'Copy-ThirdPartyNotices.ps1') -PublishDirectory $stage -PackageDirectory $cache.Trim()
    Copy-Item -LiteralPath (Join-Path $root 'security.example.json') -Destination $stage
    if (Test-Path -LiteralPath (Join-Path $stage 'security.json')) { throw 'Unexpected private security configuration in staging.' }
}
$private = Get-ChildItem -LiteralPath $stage -Recurse -File | Where-Object {
    $_.Name -in @('security.json','settings.json','currency.json') -or $_.Name -match '\.(db(?:-(?:wal|shm))?|sqlite|xlsx|log|lnk|pfx)$'
}
if ($private) { throw 'The staged app contains private or generated data.' }
$former = Join-Path $distribution ('previous-' + [guid]::NewGuid().ToString('N'))
if (Test-Path -LiteralPath $published) { Move-Item -LiteralPath $published -Destination $former }
try { Move-Item -LiteralPath $stage -Destination $published }
catch {
    if (Test-Path -LiteralPath $former) { Move-Item -LiteralPath $former -Destination $published }
    throw
}

& $InnoCompiler /Q (Join-Path $root 'installer/CommissionManager.iss')
if ($LASTEXITCODE) { throw 'International installer compilation failed.' }
$zip = Join-Path $distribution 'CommissionManager-English-win-x64.zip'
$temp = Join-Path $distribution ('portable-' + [guid]::NewGuid().ToString('N') + '.zip')
[IO.Compression.ZipFile]::CreateFromDirectory($published, $temp)
[IO.File]::Move($temp, $zip, $true)
$setup = Join-Path $distribution 'CommissionManager-English-Setup-win-x64.exe'
Get-FileHash -Algorithm SHA256 -LiteralPath $zip,$setup |
    ForEach-Object { "$($_.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_.Path))" } |
    Set-Content -LiteralPath (Join-Path $distribution 'SHA256SUMS-English.txt') -Encoding utf8
