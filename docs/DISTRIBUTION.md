# Commission Manager distribution terms

Commission Manager first-party source is licensed under the MIT license. The separate terms and notices in `ThirdPartyNotices` cover the components bundled with this distribution.

The application includes unmodified Windows SDK redistributable components for use with this Windows program. Please read `ThirdPartyNotices/Upstream/Windows-SDK.txt` before installing or running it. By installing or using the Windows SDK components you accept Microsoft's terms. If you decline those terms, discontinue installation and use of the Windows SDK components.

Certain components of the Windows .NET runtime also use the Microsoft .NET Library License. Read `ThirdPartyNotices/Upstream/Microsoft-DotNet-Library.txt` before using those components.

For portable use, extract the entire archive and run CommissionManager.App.exe.

- **Persian Edition:** stores data in %LocalAppData%\CommissionManager. To configure Base Settings for a fresh portable or installed copy, copy security.example.json to security.json beside the executable and supply your own password. The existing project shortcut continues using its configured owner file.
- **International Edition:** stores data in %LocalAppData%\CommissionManager-English. Choose a currency and create the local Base Settings password on first launch.

The editions have different installer identities and do not share business data. Both installers are unsigned. Verify distribution files against the release's SHA-256 manifest.

## Build v1.2.4

Use the v1.2.4 tag with Windows, the .NET 10 SDK, PowerShell 7 and Inno Setup 6. Restore the locked dependency set for each edition and build both packages from the same checkout.

~~~powershell
foreach ($edition in 'Persian', 'International') {
    dotnet restore CommissionManager.slnx --locked-mode "-p:Edition=$edition"
}
pwsh -File scripts/Publish-Editions.ps1 -NoRestore -InnoCompiler ISCC
~~~

Both package formats include the MIT license and third-party notices. Each run writes to a new distribution directory.
