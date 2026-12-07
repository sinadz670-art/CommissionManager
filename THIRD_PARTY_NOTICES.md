# Third-party notices

The bundled Vazirmatn fonts are copyright The Vazirmatn Project Authors and use the SIL Open Font License 1.1. The original license is included with the fonts and in the application distributions. [Vazirmatn license](src/CommissionManager.App/Assets/OFL.txt)

The Windows builds use the .NET and Windows Desktop runtimes and include managed and native libraries restored from NuGet. The distribution’s `ThirdPartyNotices` directory records the runtime package IDs, exact versions, license metadata, and the original license and notice files present in the restored packages. Dependency versions and hashes are pinned in `Directory.Packages.props` and the NuGet lock files.

OpenTK 4.3.0 and GLWpfControl 4.2.3 use MIT. The release includes the versioned upstream license files, OpenTK's third-party notices, and the GLFW license shipped in its NuGet package. The AdvancedDLSupport exception is referenced in the upstream notices. The package does not ship an AdvancedDLSupport assembly. [OpenTK 4.3.0](https://github.com/opentk/opentk/tree/4.3.0) · [GLWpfControl 4.2.3](https://github.com/opentk/GLWpfControl/tree/4.2.3)

Microsoft lists the Windows SDK .NET projection and WinRT runtime files for redistribution in unmodified object-code form as part of a Windows application. The WPF shader compiler is separately identified as a Windows SDK component by .NET. The installer presents the SDK terms, and the portable ZIP carries the terms and a first-use notice. [Windows SDK terms](https://learn.microsoft.com/en-us/legal/windows-sdk/license) · [Microsoft REDIST.TXT](https://learn.microsoft.com/en-us/legal/windows-sdk/redist) · [.NET Windows license information](https://github.com/dotnet/core/blob/main/license-information-windows.md)

The Windows .NET runtime also contains components licensed under the Microsoft .NET Library License. The distributed notice includes Microsoft's text for those components. [Microsoft .NET Library License](https://dotnet.microsoft.com/en-us/dotnet_library_license.htm)

The project’s first-party source uses the [MIT license](LICENSE). Third-party licenses, terms, and notices accompany the packages.
