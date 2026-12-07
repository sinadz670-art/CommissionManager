param([string]$Dotnet = 'dotnet', [string]$InnoCompiler = 'ISCC', [switch]$PublishOnly)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$artifacts = Join-Path $root 'artifacts'
$stable = Join-Path $artifacts 'app'
$token = [Guid]::NewGuid().ToString('N')
$stage = Join-Path $artifacts "app-next-$token"
$previous = Join-Path $artifacts "app-previous-$token"
$exe = Join-Path $stable 'CommissionManager.App.exe'
$project = Join-Path $root 'src/CommissionManager.App/CommissionManager.App.csproj'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
& $Dotnet publish $project -c Release -r win-x64 --self-contained true -p:RestoreLockedMode=true -p:DebugType=none -p:DebugSymbols=false -o $stage
if ($LASTEXITCODE -or !(Test-Path -LiteralPath (Join-Path $stage 'CommissionManager.App.exe'))) {
    throw 'Publish failed. The current local release is available.'
}
$packageDirectory = & $Dotnet msbuild $project -nologo -getProperty:NuGetPackageRoot
if ($LASTEXITCODE -or !$packageDirectory) { throw 'Could not locate restored package notices.' }
& (Join-Path $PSScriptRoot 'Copy-ThirdPartyNotices.ps1') -PublishDirectory $stage -PackageDirectory $packageDirectory.Trim()
$template = Join-Path $root 'security.example.json'
$config = Join-Path $root 'security.json'
if (!(Test-Path -LiteralPath $config)) { [IO.File]::Copy($template, $config, $false) }
$stableSecurity = Join-Path $stable 'security.json'
$fallback = if (Test-Path -LiteralPath $stableSecurity) { $stableSecurity } else { $template }
Copy-Item -LiteralPath $fallback -Destination (Join-Path $stage 'security.json')
if (Get-Process -Name 'CommissionManager.App' -ErrorAction SilentlyContinue | Where-Object Path -eq $exe) {
    throw 'Close the running local release and retry publishing.'
}
if (Test-Path -LiteralPath $stable) { Move-Item -LiteralPath $stable -Destination $previous }
try { Move-Item -LiteralPath $stage -Destination $stable }
catch {
    if (Test-Path -LiteralPath $previous) { Move-Item -LiteralPath $previous -Destination $stable }
    throw
}

$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut((Join-Path $root 'Commission Manager.lnk'))
$link.TargetPath = $exe
$link.Arguments = '--security-config "' + $config + '"'
$link.WorkingDirectory = $stable
$link.IconLocation = "$exe,0"
$link.Description = 'Commission Manager'
$link.Save()

if (!$PublishOnly) {
    & $InnoCompiler /Q (Join-Path $root 'installer/CommissionManager.iss')
    if ($LASTEXITCODE) { throw 'Installer compilation failed.' }
    $zip = Join-Path $artifacts 'CommissionManager-win-x64.zip'
    $stagedZip = Join-Path $artifacts "portable-$token.zip"
    tar.exe -a -cf $stagedZip --exclude './security.json' -C $stable .
    if ($LASTEXITCODE) { throw 'Portable archive compilation failed.' }
    $archive = [IO.Compression.ZipFile]::Open($stagedZip, [IO.Compression.ZipArchiveMode]::Update)
    try {
        if ($archive.Entries | Where-Object { $_.Name -eq 'security.json' }) { throw 'Unexpected security configuration in portable staging.' }
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $template, 'security.example.json')
    }
    finally { $archive.Dispose() }
    [IO.File]::Move($stagedZip, $zip, $true)
    Get-FileHash -Algorithm SHA256 -LiteralPath $zip,(Join-Path $artifacts 'installer/CommissionManager-Setup-win-x64.exe') |
        ForEach-Object { "$($_.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_.Path))" } |
        Set-Content -LiteralPath (Join-Path $artifacts 'SHA256SUMS.txt')
}
