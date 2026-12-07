param([Parameter(Mandatory)][string]$Scratch)
$ErrorActionPreference='Stop'
$key='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{B0FBD05A-24CF-4510-AB67-9A800E5761CF}_is1'
if (Test-Path -LiteralPath $key) { throw 'Existing installer registration must be preserved.' }
if (Get-Process CommissionManager.App -ErrorAction SilentlyContinue) { throw 'An application instance is running.' }
$root=Split-Path $PSScriptRoot -Parent
$target=Join-Path $Scratch 'install-check'
$db=Join-Path $Scratch '100/Data/commission.db'
$hash=(Get-FileHash -LiteralPath $db).Hash
$new=(Resolve-Path (Join-Path $root 'artifacts/installer/CommissionManager-Setup-win-x64.exe')).Path
function Install($path,$expected) {
 $p=Start-Process -FilePath $path -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/NOICONS',('/DIR="'+$target+'"')) -WindowStyle Hidden -Wait -PassThru
 if ($p.ExitCode -or (Get-ItemProperty -LiteralPath $key).DisplayVersion -ne $expected) { throw "Install failed for $expected (exit $($p.ExitCode))" }
 if ((Get-FileHash -LiteralPath $db).Hash -ne $hash) { throw 'Synthetic data changed' }
}
function Uninstall {
 $record=(Get-ItemProperty -LiteralPath $key).InstallLocation.TrimEnd('\')
 if ((Resolve-Path -LiteralPath $record).Path -ne (Resolve-Path -LiteralPath $target).Path) { throw 'Unexpected uninstall destination' }
 $p=Start-Process -FilePath (Join-Path $target 'unins000.exe') -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART') -WindowStyle Hidden -Wait -PassThru
 if ($p.ExitCode -or (Test-Path -LiteralPath $key) -or (Get-FileHash -LiteralPath $db).Hash -ne $hash) { throw 'Uninstall check failed' }
}
Install (Join-Path $Scratch 'baseline-setup.exe') '1.0.0'
Install $new '1.0.1'
Uninstall
Install $new '1.0.1'
Uninstall
'Installed baseline in scratch, upgraded in place, uninstalled, reinstalled and cleaned up. Synthetic database beside the install scope kept identical SHA-256. Installer launch was suppressed throughout.' | Set-Content (Join-Path $root 'artifacts/audit/results/installer-lifecycle.txt')
$timer=[Diagnostics.Stopwatch]::StartNew()
Start-Process -FilePath (Join-Path $root 'Commission Manager.lnk')
do {
 Start-Sleep -Milliseconds 50
 $app=Get-Process CommissionManager.App -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1
} until ($app -or $timer.Elapsed.TotalSeconds -gt 25)
if (!$app) { throw 'Warm start did not acquire a window.' }
[pscustomobject]@{warmWindowMs=$timer.Elapsed.TotalMilliseconds} | ConvertTo-Json | Set-Content (Join-Path $root 'artifacts/audit/results/shortcut-warm.json')
