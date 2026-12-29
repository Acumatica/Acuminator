# Acuminator Console Runner

**Acuminator Console Runner** is a standalone command-line tool that performs Acuminator static code analysis of .NET projects and solutions based on Acumatica Framework.
Acuminator Console Runner serves as a command-line interface (CLI) for Acuminator code analysis that allows to run it outside of IDE. Such tool is useful for CI/CD pipelines and other automated scenarios.

## Table of Contents

* [Prerequisites](#prerequisites)
* [Installation](#installation)
  * [Standalone Executable](#standalone-executable)
  * [.NET Tool](#net-tool)
    * [Install Tool Globally](#install-tool-globally)
    * [Install Tool Locally](#install-tool-locally)
    * [Run Tool Once Without Installation](#run-tool-once-without-installation)
* [Analysis](#analysis)
* [Exit Codes](#exit-codes)
* [Command Line Arguments](#command-line-arguments)
  * [Analysis Command Line Arguments](#analysis-command-line-arguments)
  * [Output Command Line Arguments](#output-command-line-arguments)
  * [Other Command Line Arguments](#other-command-line-arguments)
* [Usage Examples](#usage-examples)
* [Acuminator Console Runner and Different .Net Runtimes](#acuminator-console-runner-and-different-net-runtimes)

## Prerequisites

Acuminator Console Runner supports analysis of .NET solutions (*.sln*) and projects (*.csproj*). The tool requires **.NET 10** runtime or a later version to run. The MSBuild should be installed on the machine
running the analysis. The runner needs MSBuild from Visual Studio or Build Tools to analyze projects that target .NET Framework and use the old style of project file (`.csproj` files written in the old 
project file format). 

The .NET SDK is required to check project targeting .NET Framework, .NET Core, or .NET runtimes and using SDK-style project file format.

## Installation

Acuminator Console Runner is available in two forms: as a .NET tool and as a standalone executable console app. Both forms provide the same functionality and accept the same command line arguments.

### Standalone Executable

The name of the executable file is `Acuminator.Runner.exe`.
You can find the latest version of Acuminator Console Runner executables in the ZIP file attached to each release of Acuminator on GitHub: https://github.com/Acumatica/Acuminator/releases.

### .NET Tool

Acuminator Console Runner can be installed as the `Acuminator.Runner` [.NET tool](https://learn.microsoft.com/en-us/dotnet/core/tools/global-tools) NuGet package. The command name of the tool is `acuminator`.
You can use the tool in the following ways.

#### Install Tool Globally.

You can install the `acuminator` tool globally.
```bash 
dotnet tool install -g Acuminator.Runner
```
`-g` option tells `dotnet tool` command to install the tool globally.

Then run the tool from any folder.
```bash 
acuminator "<path to solution/project>"
```

To update the globally installed tool, run `dotnet tool update -g Acuminator.Runner`.

#### Install Tool Locally.

Use the following command to install the tool locally for a directory and its subdirectories.
```bash
dotnet tool install Acuminator.Runner
```

Then you can run the `acuminator` local tool with either `dotnet acuminator` or `dotnet tool run acuminator` commands.
```bash
dotnet acuminator "<path to solution/project>"
dotnet tool run acuminator "<path to solution/project>"
```

The local installation approach uses a [tool manifest file](https://learn.microsoft.com/en-us/dotnet/core/tools/local-tools-how-to-use#create-a-manifest-file) with a list of .NET tools available in the directory. 
You don't need to create the manifest file yourself. The `dotnet tool install` command will create it automatically if it does not exist in the directory. 
This is convenient for CI/CD pipelines because the tool and its version are pinned in the tool manifest file which usually is committed to the repository.
All repository maintainers can easily use the same set of .NET tools and CI/CD pipelines that use those tools. There is no need for the initial setup of the tools on each machine.
After you clone the repository on another machine, run `dotnet tool restore` to install the tools listed in the manifest. 

#### Run Tool Once Without Installation
Starting with `.NET 10.0.100`, you can run `acuminator` .NET tool without a permanent installation using the [dnx](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-tool-exec) command.
```bash 
dnx Acuminator.Runner -- "<path to solution/project>"
```

The `dnx` ("dotnet tool exec") command provides a one-shot tool invocation mode for .NET tools which does not modify system's `PATH` environment variable or require permanent installation. 
When you run dotnet tool exec, the command:

- Checks the version (or version range) of the tool you specified (or the latest version if none is specified) against your configured NuGet feeds to decide which package to download.
- Downloads the specified package to the NuGet cache (if not already present).
- Invokes the tool with any provided arguments.
- Returns the tool's exit code.

Note that the `--` argument is required to separate `dnx` arguments from the tool arguments. Everything after `--` will be passed to Acuminator Console Runner as arguments. 
You can find more details in the [documentation](https://learn.microsoft.com/en-us/dotnet/core/tools/global-tools-how-to-use).

## Analysis

Acuminator enforces Acumatica-specific development rules and best practices, helping developers to ensure that their code adheres to the standards required for customization and extension of Acumatica ERP.
Acuminator diagnostics are designed to help developers avoid common mistakes, enforce architectural guidelines, and ensure compatibility with Acumatica extensibility model. 

Among the things checked by Acuminator are:
- **Graphs and DACs:** Acuminator checks that Acumatica Graphs and DACs follow Acumatica's required best practices and conventions.
- **DAC Field Attributes:** Acuminator checks for proper declaration of Acumatica Framework attributes declared on DAC field properties.
- **Event Handlers:** Acuminator verifies correct usage of graph event handler methods such as ``RowSelected`` or ``FieldUpdated``).
- **Prohibited API Usage:** Acuminator detects the use of Acumatica internal APIs or APIs that are discouraged or unsupported in customizations of Acumatica ERP.

You can find the list of all Acuminator diagnostics in this [summary](https://github.com/Acumatica/Acuminator/blob/dev/docs/Summary.md).

Acuminator also provides its own mechanism for diagnostics suppression, which allows developers to selectively suppress specific diagnostics in their code. This is useful when a particular diagnostic 
is not applicable or when a developer has a valid reason to ignore it. The suppression mechanism can be applied via comments in the code or through special Acuminator suppression files.

## Exit Codes

Acuminator Console Runner was designed for integration into continuous integration processes and automated testing. The exit codes returned by the app follow common shell-scripting conventions.
The following table lists the exit codes returned by the Acuminator Console Runner.

| Exit Code | Description                                                                                                                                                                              |
|---------- |------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
|    `0`    | Acuminator Console Runner finished the execution successfully and the analyzed code passed the Acuminator code analysis validation.                                                      |
|    `1`    | Acuminator Console Runner finished the execution successfully but the analyzed code did not pass the Acuminator code analysis validation.                                                |
|    `2`    | The execution of Acuminator Console Runner has been cancelled. This can happen if you started the validation in the interactive mode (which is the default mode) and pressed "Ctrl + C" keys. |
|    `4`    | The execution of Acuminator Console Runner has been interrupted by a runtime error.                                                                                                           |

When you integrate Acuminator Console Runner into your CI/CD pipeline, you can use these exit codes to determine the outcome of the code analysis and take appropriate actions based on the results.
The exit codes `0` and `1` indicate that the analysis completed successfully, so you can use them ot judge whether the code passed or failed the validation. 
The exit codes `2` and `4` indicate that the analysis was interrupted or failed due to an unexpected runtime error. You can use them to detect incidents in your automated testing.


## Command Line Arguments

The Acuminator Console Runner provides several command line arguments to configure its code analysis and the format of the generated report. Run the tool with `--help` argument to see the documentation 
for all supported command line arguments in the console.

All command line arguments can be divided into the following three groups:
- Code analysis arguments: These arguments control how the code analysis is performed.
- Output arguments: These arguments control how the results of the code analysis are reported.
- Other arguments: These additional arguments control different aspects of the Acuminator Console Runner.

### Analysis Command Line Arguments

| Argument                               | Description                                                                                                                                                                                                                                                                                |
|--------------------------------------- |--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `codeSource` (position 0)              | Required. This argument should be specified first. The argument contains a path to the *code source* which will be validated.<br>The term *code source* is a general term that describes something that can provide source code to the tool. Currently, the supported code sources are C# projects and C# solutions. |
| `--disable-suppression`                | Optional. A flag that indicates that the code analysis will report Acuminator errors suppressed with Acuminator suppression mechanisms.                                                                                                                                                   |
| `--isv-mode`                           | Optional. A flag that enables ISV-specific analysis mode. In this mode, Acuminator performs stricter code analysis with extra diagnostics. The severity of some diagnostics is also increased from *Warning* to *Error*. The name of this mode is inspired by the Acumatica certification process for customizations developed by Independent Software Vendors (ISV). The certification uses stricter Acuminator analysis in the ISV mode to validate such customizations. |
| `--enable-PX1007`                      | Optional. A flag that enables the [**PX1007**](https://github.com/Acumatica/Acuminator/blob/dev/docs/diagnostics/PX1007.md) diagnostic. This diagnostic checks the presence of XML documentation comments on DACs and DAC fields. It is used internally in Acumatica development processes but disabled by default.                               |
| `--disable-PX1099`                     | Optional. A flag that disables the [**PX1099**](https://github.com/Acumatica/Acuminator/blob/dev/docs/diagnostics/PX1099.md) diagnostic. The **PX1099** diagnostic detects APIs that should not be used with Acumatica Framework.                                                                                                                                |
| `--enable-info-diagnostics`            | Optional. A flag that enables Acuminator informational diagnostics with severity `Info`.                                                                                                                                                                                                      |
| `--banned-APIs-path`                   | Optional. A path to a file with a custom list of banned APIs for the **PX1099** diagnostic. For more details about custom files with banned APIs and the format of banned APIs, see [**PX1099** documentation](https://github.com/Acumatica/Acuminator/blob/dev/docs/diagnostics/PX1099.md).                                                                        |
| `--allowed-APIs-path`                  | Optional. A path to a file with a custom list of allowed APIs for the **PX1099** diagnostic. For more details about allowed APIs, custom files with allowed APIs, and the format of allowed APIs, see [**PX1099** documentation](https://github.com/Acumatica/Acuminator/blob/dev/docs/diagnostics/PX1099.md).                                                      |
| `-w`, `--work-mode`                    | Optional. The mode in which Acuminator should work.<br><br>The following work modes are available:<br> - `report-errors` outputs errors if they are not suppressed with Acuminator suppression mechanisms. It is used by default.<br> - `generate-suppressions` generates suppression records in Acuminator suppression files for all errors it finds in the code.<br> - `report-and-generate` combines the first and the second modes. |


### Output Command Line Arguments

| Argument                               | Description                                                                                                                                                                                                                                     |
|--------------------------------------- |-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `-f`, `--file`                         | Optional. A path to the output file. If not specified, the report with analysis results will be outputted to the console window.                                                                                                                    |
| `--output-absolute-paths-for-errors`   | Optional. A flag that regulates how the locations of errors are outputted. By default, the report contains file paths relative to the containing project directory. However, if this flag is set, the absolute file paths are used.        |
| `--format`                             | Optional. The output format of the report. The following values are supported: `text` (default) or `json`.                                                                                                                                                           |
| `-g`, `--grouping`                     | Optional. The way the diagnostics are grouped in the report. The expected value is a combination of symbols `f`/`F` (files) and `d`/`D` (diagnostic IDs). For example: `-g fd` groups found errors by the file and diagnostic ID.                                                 |

### Other Command Line Arguments

| Argument                               | Description                                                                                                                                                                                                                                                                                            |
|--------------------------------------- |--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `-v`, `--verbosity`                    | Optional. Specifies logger verbosity. The available values are taken from the `Serilog.Events.LogEventLevel` enum. The following value are available: `Verbose`, `Debug`, `Information`, `Warning`, `Error`, `Fatal`. By default, the logger uses the `Information` verbosity. |
| `--non-interactive`                    | Optional. A flag that forces the Acuminator Console Runner to run in non-interactive mode. In this mode, some interactive features such as interactive cancellation of the analysis with "Ctrl + C" are disabled. This mode is useful when Acuminator is executed in automated environments like CI/CD pipelines where no user interaction is possible. Some automated environments such as Azure Pipelines may throw an error if the application attempts to use one of the interactive features. |
| `--help`                               | Optional. A flag that allows you to see the description of all available command line arguments in the console. Use this flag without any other arguments.                                                                                                                                                                        |
| `--version`                            | Optional. A flag that allows you to see the Acuminator Console Runner's version. Use this flag without any other arguments.                                                                                                                                                                                                              |

## Usage Examples

Below are examples of how you can run Acuminator Console Runner from the command line. The examples use the standalone executable `Acuminator.Runner.exe`. 
If you use the .NET tool, replace `Acuminator.Runner.exe` in the examples with the `acuminator` command (or with `dotnet acuminator` for a tool installed locally). The command line arguments are the same.
```console
Acuminator.Runner.exe <path to solution/project> --verbosity Debug --format json -f <path to output file> -g <grouping> --enable-PX1007 --disable-PX1099
```
The same command for the .NET tool looks as follows.
```console
acuminator <path to solution/project> --verbosity Debug --format json -f <path to output file> -g <grouping> --enable-PX1007 --disable-PX1099
```
The example with real values will look as follows.
```console
Acuminator.Runner.exe "..\..\..\..\..\Samples\PX.Objects.HackathonDemo\PX.Objects.HackathonDemo\PX.Objects.HackathonDemo.csproj" --verbosity Debug --format json -f report.json -g FD --enable-PX1007 --disable-PX1099
```
The command above will analyze the `PX.Objects.HackathonDemo` project, output the report in the JSON format to the `report.json` file, group diagnostics by file and diagnostic ID, enable the **PX1007** diagnostic, 
and disable the **PX1099** diagnostic. The verbosity of the logger will be set to `Debug`.

To run Acuminator analysis in a plain text format with default code analysis settings and output it to console, you can use the following command.
```console
Acuminator.Runner.exe "..\..\..\..\..\Samples\PX.Objects.HackathonDemo\PX.Objects.HackathonDemo\PX.Objects.HackathonDemo.csproj"
```
This command does not specify any grouping for diagnostics, so they will be outputted in a flat ordered list for each analyzed project. Note, that if you run the analysis for the C# solution, 
diagnostics will always be grouped by project. 

## Acuminator Console Runner and Different .Net Runtimes

Currently, Acuminator Console Runner is based on `.NET 10.0` runtime. However, the runner should be able to analyze projects targeting different .NET runtimes including .Net Framework thanks
to the out-of-process load of the project information done by the `Microsoft.CodeAnalysis.Workspaces.MSBuild` library via `MSBuildWorkspace` API.
Starting from `Microsoft.CodeAnalysis.Workspaces.MSBuild` version 4.9, this library provides an internal out-of-process mechanism to load the project using a version of MSBuild corresponding to project file's format:
 - For the legacy C# project format, it uses MSBuild targeting .NET Framework.
 - For SDK style projects, it uses MSBuild from .NET SDK.
   .NET SDK should be installed on the machine running the analysis to analyze projects in the SDK-style format. For more details about the SDK-style format, see https://learn.microsoft.com/en-us/dotnet/core/project-sdk/overview.
