param(
    [Parameter(Mandatory)][string]$PublishDirectory,
    [Parameter(Mandatory)][string]$PackageDirectory
)

$ErrorActionPreference = 'Stop'
$manifest = Get-Content -Raw -LiteralPath (Join-Path $PublishDirectory 'CommissionManager.App.deps.json') | ConvertFrom-Json -AsHashtable
$target = $manifest.targets[$manifest.runtimeTarget.name]
$destination = Join-Path $PublishDirectory 'ThirdPartyNotices'
New-Item -ItemType Directory -Path $destination | Out-Null
$root = Split-Path $PSScriptRoot -Parent
Copy-Item -LiteralPath (Join-Path $root 'docs/licenses') -Destination (Join-Path $destination 'Upstream') -Recurse
Copy-Item -LiteralPath (Join-Path $root 'LICENSE'), (Join-Path $root 'docs/DISTRIBUTION.md') -Destination $PublishDirectory
$entries = foreach ($entry in ($target.GetEnumerator() | Sort-Object Key)) {
    if ($entry.Key.StartsWith('CommissionManager.') -or
        !(('runtime', 'native', 'resources', 'runtimeTargets').Where({ $entry.Value.ContainsKey($_) }))) { continue }
    $name, $version = $entry.Key.Split('/')
    $name = $name -creplace '^runtimepack\.', ''
    $package = Join-Path $PackageDirectory ($name.ToLowerInvariant() + '/' + $version)
    $spec = Get-ChildItem -LiteralPath $package -File -Filter '*.nuspec' | Select-Object -First 1
    if (!$spec) { throw "NuGet metadata missing for $name $version." }
    $metadata = ([xml](Get-Content -Raw -LiteralPath $spec.FullName)).package.metadata
    $license = if ($metadata.license -is [System.Xml.XmlElement]) { $metadata.license.InnerText }
        elseif ($metadata.license) { $metadata.license }
        else { $metadata.licenseUrl }
    if ($name.StartsWith('OpenTK.') -and $version -eq '4.3.0') { $license = 'MIT and upstream notices' }
    if ($name -eq 'OpenTK.GLWpfControl') { $license = 'MIT' }
    $files = Get-ChildItem -LiteralPath $package -File | Where-Object Name -Match '^(license|copying|notice|third[-_ ]?party[-_ ]?notices?)(\.|$)'
    if ($files) {
        $folder = Join-Path $destination "$name-$version"
        New-Item -ItemType Directory -Path $folder | Out-Null
        foreach ($file in $files) { Copy-Item -LiteralPath $file.FullName -Destination $folder }
    }
    '| {0} | {1} | {2} | {3} |' -f $name, $version, ($license ?? 'See upstream terms'), ($metadata.copyright ?? $metadata.authors)
}
@('# Third-party runtime packages', '', '| Package | Version | License metadata | Copyright or author |', '| --- | --- | --- | --- |') + $entries |
    Set-Content -LiteralPath (Join-Path $destination 'PACKAGES.md') -Encoding utf8
