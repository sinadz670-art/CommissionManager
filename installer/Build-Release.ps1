param([string]$Dotnet = 'dotnet', [string]$InnoCompiler = 'ISCC', [switch]$PublishOnly)
& (Join-Path (Split-Path $PSScriptRoot -Parent) 'scripts/Publish-Local.ps1') -Dotnet $Dotnet -InnoCompiler $InnoCompiler -PublishOnly:$PublishOnly
