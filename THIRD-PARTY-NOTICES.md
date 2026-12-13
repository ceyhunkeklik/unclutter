# Third-party notices

Unclutter is licensed under the MIT License (see [LICENSE](LICENSE)). The
release builds include the third-party components listed below. Each is
distributed under its own license, shown here as published with the package.

## .NET runtime

The release builds are self-contained and include the .NET runtime.

- **.NET runtime 11**: MIT License. <https://github.com/dotnet/runtime>
  (its own third-party notices are at
  <https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT>).

## NuGet packages

| Package | Version | License |
| --- | --- | --- |
| CommunityToolkit.Mvvm | 8.4.2 | MIT |
| Microsoft.Extensions.Configuration | 11.0.1 | MIT |
| Microsoft.Extensions.Configuration.Binder | 11.0.1 | MIT |
| Microsoft.Extensions.Configuration.CommandLine | 11.0.1 | MIT |
| Microsoft.Extensions.Configuration.EnvironmentVariables | 11.0.1 | MIT |
| Microsoft.Extensions.Configuration.FileExtensions | 11.0.1 | MIT |
| Microsoft.Extensions.Configuration.Json | 11.0.1 | MIT |
| Microsoft.Extensions.Configuration.UserSecrets | 11.0.1 | MIT |
| Microsoft.Extensions.DependencyInjection | 11.0.1 | MIT |
| Microsoft.Extensions.Diagnostics | 11.0.1 | MIT |
| Microsoft.Extensions.FileProviders.Physical | 11.0.1 | MIT |
| Microsoft.Extensions.FileSystemGlobbing | 11.0.1 | MIT |
| Microsoft.Extensions.Hosting | 11.0.1 | MIT |
| Microsoft.Extensions.Logging | 11.0.1 | MIT |
| Microsoft.Extensions.Logging.Configuration | 11.0.1 | MIT |
| Microsoft.Extensions.Logging.Console | 11.0.1 | MIT |
| Microsoft.Extensions.Logging.Debug | 11.0.1 | MIT |
| Microsoft.Extensions.Logging.EventLog | 11.0.1 | MIT |
| Microsoft.Extensions.Logging.EventSource | 11.0.1 | MIT |
| Microsoft.Extensions.Options.ConfigurationExtensions | 11.0.1 | MIT |
| System.Diagnostics.EventLog | 11.0.1 | MIT |
| Serilog | 4.4.2 | Apache-2.0 |
| Serilog.Extensions.Hosting | 11.0.1 | Apache-2.0 |
| Serilog.Extensions.Logging | 11.0.1 | Apache-2.0 |
| Serilog.Sinks.File | 8.0.0 | Apache-2.0 |
| Microsoft.WindowsAppSDK.WinUI, .Foundation, .InteractiveExperiences, .Base | 2.7.2 | Microsoft Software License Terms for the Windows App SDK |
| Microsoft.Web.WebView2 | 1.0.3719.77 | BSD-style license, Copyright (C) Microsoft Corporation |
| Microsoft.Windows.SDK.NET.Ref (Microsoft.Windows.SDK.NET.dll, WinRT.Runtime.dll) | 10.0.19041.87 | Microsoft Windows SDK license terms, <https://aka.ms/WinSDKLicenseURL> |

The Microsoft software license terms ship as `license.txt` inside each of
those NuGet packages; the Windows App SDK is published at
<https://github.com/microsoft/windowsappsdk>. Microsoft.Windows.SDK.BuildTools
is used only to build the app and is not part of the release.

The Windows Installer package is built with the WiX Toolset 5.0.2
(<https://wixtoolset.org>, Microsoft Reciprocal License, MS-RL). The setup
dialogs and their images come from WixToolset.UI.wixext and are part of the
`.msi` file. WiX 5 is used on purpose: later WiX versions ask projects that earn
money to accept the Open Source Maintenance Fee agreement.

## License texts

- MIT License: <https://licenses.nuget.org/MIT>
- Apache License 2.0: <https://licenses.nuget.org/Apache-2.0>
- Microsoft Reciprocal License: <https://licenses.nuget.org/MS-RL>
- Microsoft.Web.WebView2 license: included in the package as `LICENSE.txt`,
  <https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3719.77/License>
