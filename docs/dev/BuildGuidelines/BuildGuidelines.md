# Build Guidelines

## Table of Contents

* [Build preparation steps](#build-preparation-steps)  
* [Acuminator Version Policy](#acuminator-version-policy)
* [Preparing a New Release](#preparing-a-new-release)
* [Packing Acuminator Console Runner as a DotNet Tool](#packing-acuminator-console-runner-as-a-dotnet-tool)
   * [Validating Packed Acuminator DotNet Tool](#validating-packed-acuminator-dotnet-tool) 
   

## Build Preparation Steps

To build Acuminator, you need to perform the following preparatory steps:

1. In the root folder of the Acuminator solution, create the _lib_ folder. 
2. Add the following DLL files from Acumatica ERP 2026 R1 Preview 1 to the _lib_ folder: 
   * _PX.Data.dll_
   * _PX.Data.BQL.Fluent.dll_
   * _PX.Common.dll_
   * _PX.Common.Std.dll_
   * _PX.BulkInsert.dll_
   * _PX.Objects.dll_
   * _PX.DbServices.dll_ ()
   These DLLs are used by Acuminator unit tests.
   You can use older versions of Acumatica ERP DLLs but there is no guarantee that Acuminator tests will work correctly and pass. The current recommended version is Acumatica ERP 2026 R1 Preview 1.
3. Build _Acuminator.sln_.
4. Make sure that the `<repo folder>\src\Acuminator\Acuminator.Tests\ExternalRunner\src\Acuminator Libs\` folder contains the `Acuminator.Analyzers` and `Acuminator.Utilities` assemblies. 
   If the assembly files are not in the specified folder, copy them from the `bin` folder of the `Acuminator.Analyzers` and `Acuminator.Utilities` projects.
5. Build the External Runner solution located in the `<repo folder>\src\Acuminator\Acuminator.Tests\ExternalRunner\src\ExternalRunner.sln` file. 
   This step required for some of the unit tests to pass.
6. Set _Acuminator.Vsix_ as the startup project in Visual Studio to debug Acuminator in an experimental version of Visual Studio. You can learn more about experimental instances of Visual Studio [here](https://learn.microsoft.com/en-us/visualstudio/extensibility/the-experimental-instance?view=visualstudio).

## Acuminator Version Policy

The Acuminator version number should consist of three numbers separated by dots such as `3.1.2`. The first number indicates a major version which is updated when Acuminator starts supporting a new version of Visual Studio or drops the support of one of the previous Visual Studio versions.
The second number is incremented for major updates with a lot of new features. The third number is usually incremented for hotfixes. The distinction between the second and the third number can be subjective and overall it's not very important which one you increment.

If one number of the new version number is incremented, then all numbers after it should be 0. For example, if the current latest released version is `3.1.2` and for the next version, you are going to increment the second number, then the version should be `3.2.0`.

Acuminator releases are not frequent. Therefore, we do not use any automation to update the Acuminator version and do it manually in the following places:

* In the `Acuminator.Analyzers`, `Acuminator.Utilities`, `Acuminator.Runner`, and `Acuminator.Tests` project files, the `<Version>` property. The version of the `Acuminator.Runner` project is also the version of the Acuminator Console Runner .NET tool package
* In the `AssemblyInfo.cs` file of the `Acuminator.Vsix` project, in the assembly attributes
* In the `source.extension.vsixmanifest` VSIX manifest file of the `Acuminator.Vsix` project, the `Version` attribute of the `Identity` tag
* In the `AcuminatorVSPackage.cs` file of the `Acuminator.Vsix` project, the `PackageVersion` constant of the `AcuminatorVSPackage` class

> **Note:** You can update the version number quickly in one step if you use Visual Studio "Find and Replace" functionality. 

## Preparing a New Release

To prepare a new Acuminator release, you need to do the following:

1. Update the Acuminator version according to the [Acuminator Version Policy](#acuminator-version-policy).
2. Cover all changes of the static code analysis in documentation, and merge the updated documentation.
3. Write release notes for the new release.
4. Make sure that Acuminator can be built successfully. Perform all steps from the [Build preparation steps](#build-preparation-steps) section.
5. Run all unit tests and make sure that they all pass.

After you complete all these steps, Acuminator can be built and released using its CI pipeline.

## Packing Acuminator Console Runner as a DotNet Tool

Acuminator Console Runner is distributed in two forms that are produced from the same `Acuminator.Runner` project:
* A standalone console application. The regular build and publish of the project produce the `Acuminator.Runner.exe` executable file with its dependencies.
* A [.NET tool](https://learn.microsoft.com/en-us/dotnet/core/tools/global-tools) NuGet package `Acuminator.Runner` with the `acuminator` command.

To create the .NET tool package with the `Release` configuration, run the following command from the repository root folder:
```powershell
dotnet pack src\Acuminator\Acuminator.Runner\Acuminator.Runner.csproj -c Release -p:SolutionDir="<repo folder>\src/" -o "<output folder>"
```
The `SolutionDir` property is required when you pack the project outside of the solution because the `Acuminator.Analyzers` project copies its assemblies to a folder relative to `$(SolutionDir)`.
The value of `SolutionDir` must end with a path separator. Use the forward slash `/` for it, as in the command above. A trailing backslash right before the closing quote (`\"`) is treated
as an escaped quote and breaks the command in `cmd.exe`, in bash, and in Windows PowerShell when the path contains spaces.

### Validating Packed Acuminator DotNet Tool

To check the package locally before you publish it, pack it with a unique prerelease package version, for example, `4.1.0-local.1`. Increment the last number each time you pack the tool again.
NuGet does not download a package again if a package with the same ID and version is already present in its cache. A unique version guarantees that you install the package that you have just packed.
The `PackageVersion` property changes only the version of the package. The versions of the assemblies stay the same.
```powershell
dotnet pack "<repo folder>\src\Acuminator\Acuminator.Runner\Acuminator.Runner.csproj" -c Release -p:SolutionDir="<repo folder>\src/" -p:PackageVersion="<package version>" -o "<output folder>"
```

Install the packed tool from the output folder into a separate folder `<tool folder>`. The `--tool-path` option installs the tool into the specified folder instead of the global tools location:
```powershell
dotnet tool install Acuminator.Runner --tool-path "<tool folder>" --add-source "<output folder>" --version "<package version>"
```

The installation creates the `acuminator.exe` executable in the `<tool folder>`. Run it to check the tool:
```powershell
& "<tool folder>\acuminator.exe" "<path to the analyzed solution or project>"
```

To check a repacked tool, update the tool in the `<tool folder>` to the new package version:
```powershell
dotnet tool update Acuminator.Runner --tool-path "<tool folder>" --add-source "<output folder>" --version "<new package version>"
```

The .NET tool package is published to NuGet as a part of the release.
