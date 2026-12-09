[CmdletBinding()]
param(
    [string]$Dotnet = 'dotnet',
    [string]$InnoCompiler = 'ISCC',
    [string]$OutputRoot,
    [switch]$NoRestore
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'src/CommissionManager.App/CommissionManager.App.csproj'
$installer = Join-Path $root 'installer/CommissionManager.iss'
if (!$OutputRoot) { $OutputRoot = Join-Path $root 'artifacts/distribution' }
$distribution = Join-Path $OutputRoot ( ([DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss', [Globalization.CultureInfo]::InvariantCulture)) + '-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Path $distribution -Force | Out-Null
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
[string[]]$options = if ($NoRestore) { @('--no-restore') } else { @('-p:RestoreLockedMode=true') }
$assets = foreach ($edition in 'Persian', 'International') {
    $editionArgument = "-p:Edition=$edition"
    $suffix = if ($edition -eq 'International') { 'English' } else { 'Persian' }
    $stage = Join-Path $distribution "app-$suffix"
    & $Dotnet publish $project -c Release -r win-x64 --self-contained true @options $editionArgument -p:DebugType=none -p:DebugSymbols=false -o $stage | Write-Host
    if ($LASTEXITCODE -or !(Test-Path -LiteralPath (Join-Path $stage 'CommissionManager.App.exe'))) { throw "$edition publish failed." }
    $cache = & $Dotnet msbuild $project -nologo $editionArgument -getProperty:NuGetPackageRoot
    if ($LASTEXITCODE -or !$cache) { throw 'Could not locate the restored package notices.' }
    & (Join-Path $PSScriptRoot 'Copy-ThirdPartyNotices.ps1') -PublishDirectory $stage -PackageDirectory $cache.Trim()
    Copy-Item -LiteralPath (Join-Path $root 'security.example.json') -Destination $stage

    $private = Get-ChildItem -LiteralPath $stage -Recurse -File | Where-Object {
        $_.Name -in @('security.json', 'settings.json', 'currency.json') -or
        $_.Name -match '\.(db(?:-.+)?|sqlite3?(?:-.+)?|xlsx?|log|lnk|pfx|p12|pem|key|pdb)$'
    }
    if ($private) { throw "$edition staging contains private or generated files." }

    & $InnoCompiler /Q "/DEdition=$edition" "/DStageDirectory=$stage" "/DDistributionDirectory=$distribution" $installer | Write-Host
    $setup = Join-Path $distribution "CommissionManager-$suffix-Setup-win-x64.exe"
    if ($LASTEXITCODE -or !(Test-Path -LiteralPath $setup)) { throw "$edition installer compilation failed." }
    $zip = Join-Path $distribution "CommissionManager-$suffix-win-x64.zip"
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip)
    $setup
    $zip
}
Get-FileHash -Algorithm SHA256 -LiteralPath $assets |
    ForEach-Object { "$($_.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_.Path))" } |
    Set-Content -LiteralPath (Join-Path $distribution 'SHA256SUMS.txt') -Encoding utf8
$distribution


