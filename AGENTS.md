# KubLog development

KubLog is a C#/.NET TUI for Windows and Linux. Keep UDP 514 as the default listener port.

## Versioning

The release establishing this policy is v.1.0.0. For each subsequent user-requested application change, increment the version once per completed task by running `./Bump-Version.ps1`. Do not increment separately for fixes within the same task, builds, platforms or CI runs. The last component runs from 0 through 100 inclusive: v.1.0.99 -> v.1.0.100 -> v.1.1.0. `KubLog.csproj` is the single version source; UI and command-line help read the assembly version.

## Validation

Run `dotnet run --project test/KubLog.Tests.csproj -c Release` for behavioral changes and publish Windows/Linux builds when updating the shipped application. Use an installed .NET 10 SDK; on this workstation it is available at `%LOCALAPPDATA%/KubScan/build-tools/dotnet/dotnet.exe`.
