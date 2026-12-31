# Acuminator

Roslyn analyzers, code fixes, and a Visual Studio extension with syntax coloring, code navigation, Code Map and other productivity features for work with Acumatica Framework code.

## Layout

- Main solution: `src\Acuminator.sln`. Projects under `src\Acuminator\`:
   - `Acuminator.Analyzers`: analyzers and code fixes, one folder per diagnostic area in the `StaticAnalysis\` folder. All diagnostic descriptors are kept in one file: `StaticAnalysis\Descriptors.cs`.
      Titles and messages: `Resources.resx`. Short diagnostic descriptions are in `DiagnosticsShortName.resx`. Default justification reasons for diagnostic suppression comments are in `DiagnosticsDefaultJustification.resx`.
   - `Acuminator.Utilities`: Core Acuminator helpers and utilities shared between other projects. Among helpers are Acuminator suppression engine, semantic models of graphs and DACs, code analysis settings, banned API readers.
   - `Acuminator.Vsix`: the Visual Studio extension. Contains code for productivity features such as syntax coloring, code navigation, BQL format, and Code Map.
   - `Acuminator.Runner`: Acuminator command-line runner. Its command line arguments are documented in `docs\AcuminatorCLI.md`.
   - `Acuminator.Tests`: xUnit tests (net48). Tests for diagnostics are in `Tests\StaticAnalysis\<Folder>\`, with test sources in a `Sources` subfolder next to each test class.
      Test infrastructure: `Verification\` (`DiagnosticVerifier`, `CodeFixVerifier`) and `Helpers\`. `EmbeddedFileDataAttribute` attribute is used as xUnit data attribute to provide source code as text input for test cases.
- Documentation stored in `docs` folder:
   - General guidelines for Acuminator development, build, and troubleshooting are stored in the `docs\dev` folder.
   - Each `PX####` diagnostic has a markdown file in `docs\diagnostics\PX####.md` with a detailed description, examples, and links to Acumatica documentation. The template page for the diagnostic documentation is `docs\dev\DocumentationGuidelines\DiagnosticDescription.md`.
   - Each `PX####` diagnostic has a brief overview row in the table in the `docs\Summary.md` file.
   - Acuminator Console Runner and its command line arguments are documented in `docs\AcuminatorCLI.md`.
   - Acuminator Diagnostic Suppression is documented in `docs\DiagnosticSuppression.md`.
   - Acuminator support of `.editorconfig` files is documented in `docs\EditorConfigSupport.md`.
   - Acuminator release notes are stored in `docs\ReleaseNotes.md`.
- Demo solution. Acuminator source code contains a demo solution located in `src\Samples\PX.Objects.HackathonDemo\PX.Objects.HackathonDemo.sln`. This solution is used for quick manual checks of the analyzers and code fixes, and for testing the Visual Studio extension.
  The solution contains a single project with a few DACs and graphs. Its code is written specifically to trigger some of the diagnostics.

## Build and run tests

Acuminator build guidelines: `docs\dev\BuildGuidelines\BuildGuidelines.md`.
The build needs the git-ignored `lib` folder at the repository root with the Acumatica `PX.*.dll` reference files. When building a single project with MSBuild directly, pass `/p:SolutionDir=<repo>\src/`: `Acuminator.Analyzers.csproj` copies
its output using `$(SolutionDir)`. End the value with `/`: with a trailing `\`, Windows PowerShell breaks the argument when the path contains a space.

Tests live in the `Acuminator.Tests` project, which currently references the VSIX project. Because VSIX projects are .Net Framework only, the tests target net48. Therefore `dotnet build` and `dotnet test` can't build or run the tests.
Use Visual Studio's `MSBuild` and `vstest.console` through the following script, which builds `src\Acuminator.sln` and runs the tests matching the filter (without `-TestClass` or `-Filter` it runs all tests):
```powershell
powershell -ExecutionPolicy Bypass -File .claude\skills\write-acuminator-tests\scripts\Run-AcuminatorTests.ps1 -TestClass <TestClassName>
```

## Write unit tests for a diagnostic
To write tests for a diagnostic, use the `write-acuminator-tests` skill.
