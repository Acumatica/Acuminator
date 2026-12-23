---
name: write-acuminator-tests
description: Use when writing, adding or extending unit tests for an Acuminator diagnostic (PX####), analyzer or code fix in the Acuminator.Tests project, or when asked for test sources or expected code-fix output for a diagnostic.
---

# Writing Acuminator Diagnostic Tests

## Overview

Acuminator tests are xUnit theory unit tests stored in `src\Acuminator\Acuminator.Tests\Tests\StaticAnalysis\<Folder>\`. Each test loads C# test sources embedded from a `Sources` folder next to the test class, 
runs one analyzer on them, and compares the reported diagnostics (ID, message, line, column) or the code-fix output with expectations. A test is finished only when it has been built and run.

## Workflow

1. **Gather context** before writing anything:
   - The descriptor(s) in `src\Acuminator\Acuminator.Analyzers\StaticAnalysis\Descriptors.cs`. Note the full property name (`PX1113_SealedGraphsAndGraphExtensions`) and whether `Rule(...)` passes a `messageFormat`.
   - The analyzer that reports it (class name contains `Analyzer`), its base type and the interfaces it implements.
   - The code fix, if any (class name contains `Fix`; its `FixableDiagnosticIds` includes the ID).
   - `docs\diagnostics\PX####.md` if present: the intended behavior and examples. Base the test scenarios on it.
   - The existing test class for the diagnostic, if any (search `Tests\StaticAnalysis` for the descriptor name), and one neighboring test class as a style model.
2. **Use the existing test class**, or create one when none exists (see Test Class Setup).
3. **Plan 1-5 scenario tests** (unless the user asks otherwise) depending on the complexity of scenario and different edge cases: 
   - Positive cases (should report diagnostics),
   - Negative cases (should not report diagnostics, test name has `_NoDiagnostic` suffix),
   - and edge cases (inheritance chains, generic types, partial types, declarations in another file, ISV vs non-ISV).

   One test per scenario: no two tests for the same scenario. When a code fix exists, its required tests (a fix test and an `_AfterCodeFix_NoDiagnostic` test for each `_Expected` file)
   come in addition to the 1-5 scenario tests.
   - Diagnostics that behave differently in ISV and non-ISV mode require two test classes (see Setup for Tests Dependent on ISV Mode).
   - Use `Test Methods`, `Naming`, and `Test Sources` sections for the instructions on tests creation.
   - In case of uncertainty about the scenarios, ask the user for clarification.
4. **Write the test sources** (see `Test Sources` section), then the test methods.
5. **Build and run** the tests (see `Verify` section) and fix them until they pass.

## Test Class Setup

Placement of test classes for the scenario: `Tests\StaticAnalysis\<Folder>\<Scenario>Tests.cs`, where `<Folder>` usually matches the analyzer's folder under `Acuminator.Analyzers\StaticAnalysis\`.
Namespace: `Acuminator.Tests.Tests.StaticAnalysis.<Folder>`.

Base class for test:
- `DiagnosticVerifier` if no code fix exists for the diagnostic (also override `GetCSharpDiagnosticAnalyzer`). Write tests only for the diagnostic, and don't write code fix tests.
- `CodeFixVerifier` if a code fix exists for the diagnostic (override both `GetCSharpDiagnosticAnalyzer` and `GetCSharpCodeFixProvider`). Write tests for both diagnostic and code fix.

The analyzer in `GetCSharpDiagnosticAnalyzer()` depends on the interfaces the `<XAnalyzer>` analyzer under test implements, directly or through its base type
(`PXGraphAggregatedAnalyzerBase` implements `IPXGraphAnalyzer`, `DacAggregatedAnalyzerBase` implements `IDacAnalyzer`, 
`LooseEventHandlerAggregatedAnalyzerBase` implements `ILooseEventHandlerAggregatedAnalyzer`):

| Analyzer under test | `GetCSharpDiagnosticAnalyzer()` returns |
|---|---|
| Implements `IPXGraphAnalyzer` | `new PXGraphAnalyzer(settings, new <XAnalyzer>())` |
| Implements `IDacAnalyzer` | `new DacAnalyzersAggregator(settings, new <XAnalyzer>())` |
| Implements `ILooseEventHandlerAggregatedAnalyzer` (analyzers of event handlers) | `new LooseEventHandlerAggregatorAnalyzer(settings, new <XAnalyzer>())` |
| Implements several of these interfaces | Separate test classes, one per aggregator, each with the sources that aggregator analyzes. Model examples: `Tests\StaticAnalysis\NoIsActiveMethodForExtension\` (`IDacAnalyzer` and `IPXGraphAnalyzer`), `Tests\StaticAnalysis\ThrowingExceptions\` (`ILooseEventHandlerAggregatedAnalyzer` and `IPXGraphAnalyzer`) |
| Derives from `PXDiagnosticAnalyzer` and has a `CodeAnalysisSettings` constructor parameter | `new <XAnalyzer>(settings)` |
| Derives from `PXDiagnosticAnalyzer` without one | `new <XAnalyzer>()` |

`settings` here stand for the code analysis settings parameter. Usually, it should be created like this:

```csharp
CodeAnalysisSettings.Default.WithStaticAnalysisEnabled()
							.WithSuppressionMechanismDisabled()
```

The defaults of `CodeAnalysisSettings.Default` are: ISV mode off, recursive analysis on, info diagnostics on, PX1007 off. 
Tests for PX1007 must add `.WithPX1007DocumentationDiagnosticEnabled()`.

### Setup for Tests Dependent on ISV Mode

For a diagnostic that behaves differently for ISV and non-ISV code, create two test classes:
- `<Name>Tests` for ISV mode, where `settings` has the additional call `.WithIsvSpecificAnalyzersEnabled()`:
  ```csharp
  CodeAnalysisSettings.Default.WithStaticAnalysisEnabled()
							.WithSuppressionMechanismDisabled()
							.WithIsvSpecificAnalyzersEnabled()
  ```
- `<Name>NonISVTests` for non-ISV mode, where `settings` has the additional call `.WithIsvSpecificAnalyzersDisabled()`:
  ```csharp
  CodeAnalysisSettings.Default.WithStaticAnalysisEnabled()
							.WithSuppressionMechanismDisabled()
							.WithIsvSpecificAnalyzersDisabled()
  ```

Some diagnostics have a separate descriptor for non-ISV mode with a `_NonISV` suffix and a different severity, 
for example `PX1027_ForbiddenFieldsInDacDeclaration` (Error) and `PX1027_ForbiddenFieldsInDacDeclaration_NonISV` (Warning). 
The verifier checks severity, so the non-ISV test class must expect the `_NonISV` descriptor when one exists. Search `Descriptors.cs` for `<PX####>_` to find it. 
Model example: `Tests\StaticAnalysis\ForbiddenFieldsInDac\DacForbiddenFieldsNonISVTests.cs`.

### Setup for Tests of Analyzers Reporting Several Diagnostics

**An analyzer that reports several diagnostics:** never change the analyzer itself to make it testable. How you isolate the tested diagnostic depends on the analyzer:
- **It has `protected virtual Check...` methods** (for example `GraphAndGraphExtensionDeclarationAnalyzer`): test one diagnostic per class through a 
  `private sealed class <Analyzer>For<PX####>Tests : <Analyzer>` nested in the test class. It overrides `SupportedDiagnostics` with only the tested descriptor, 
  and overrides every check method for the other diagnostics with an empty body. 
  Read the analyzer to map each `Check...` method to the descriptor it reports: keep the tested diagnostic's method and stub all the others 
  (the stubbed set differs for each diagnostic, so don't copy it from the model). Model example: `Tests\StaticAnalysis\DeclarationAnalysisGraph\SealedGraphsAndGraphExtensionsTests.cs`.

- **Its checks are private or static** (for example `DacPropertyAttributesAnalyzer`): use the analyzer as it is, and write sources that trigger only the tested diagnostic. 
  Model example: `Tests\StaticAnalysis\DacPropertyAttributes\`.

- Report to user, if it is impossible to write isolated tests for a diagnostic without changing the analyzer. The user may decide to change the analyzer to make it testable, 
  or to accept that the diagnostic can't be tested.

## Example

```csharp
using System;
using System.Collections.Immutable;
using System.Threading.Tasks;

using Acuminator.Analyzers.StaticAnalysis;
using Acuminator.Analyzers.StaticAnalysis.PXGraph;
using Acuminator.Analyzers.StaticAnalysis.DeclarationAnalysisGraph;
using Acuminator.Tests.Helpers;
using Acuminator.Tests.Verification;
using Acuminator.Utilities;
using Acuminator.Utilities.Roslyn.Semantic;
using Acuminator.Utilities.Roslyn.Semantic.PXGraph;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;

using Xunit;

namespace Acuminator.Tests.Tests.StaticAnalysis.DeclarationAnalysisGraph;

public class SealedGraphsAndGraphExtensionsTests : CodeFixVerifier
{
	protected override DiagnosticAnalyzer GetCSharpDiagnosticAnalyzer() =>
		new PXGraphAnalyzer(
			CodeAnalysisSettings.Default.WithStaticAnalysisEnabled()
										.WithSuppressionMechanismDisabled(),
			new GraphAndGraphExtensionDeclarationAnalyzerForPX1113Tests());

	protected override CodeFixProvider GetCSharpCodeFixProvider() =>
		new TypeModifiersFix();

	[Theory]
	[EmbeddedFileData(@"SealedGraphsAndGraphExtensions\SealedGraphExtension.cs")]
	public Task SealedGraphExtension(string source) =>
		VerifyCSharpDiagnosticAsync(source,
			Descriptors.PX1113_SealedGraphsAndGraphExtensions.CreateFor(6, 9),
			Descriptors.PX1113_SealedGraphsAndGraphExtensions.CreateFor(11, 9));

	[Theory]
	[EmbeddedFileData(@"SealedGraphsAndGraphExtensions\RegularGraphAndGraphExtension.cs")]
	public Task Regular_GraphsAndGraphExtensions_NoDiagnostic(string source) =>
		VerifyCSharpDiagnosticAsync(source);

	[Theory]
	[EmbeddedFileData(@"SealedGraphsAndGraphExtensions\SealedGraphExtension_Expected.cs")]
	public Task SealedGraphExtension_AfterCodeFix_NoDiagnostic(string source) =>
		VerifyCSharpDiagnosticAsync(source);

	#region Code Fix Tests
	[Theory]
	[EmbeddedFileData(@"SealedGraphsAndGraphExtensions\SealedGraphExtension.cs",
						@"SealedGraphsAndGraphExtensions\SealedGraphExtension_Expected.cs")]
	public Task Sealed_GraphExtension_CodeFix_RemoveSealed(string source, string expected) =>
		VerifyCSharpFixAsync(source, expected);
	#endregion

	// private sealed class GraphAndGraphExtensionDeclarationAnalyzerForPX1113Tests ... (see Test Class Setup)
}
```

## Test Methods

- Test methods have `[Theory]` and `[EmbeddedFileData(...)]` attributes. The method returns `Task`, has no `async` and no `virtual` modifiers, and is expression-bodied: 
  `public Task Name(string source) => VerifyCSharpDiagnosticAsync(...);`. 
  This repo style applies to test methods even where general code style forbids one-liners.
- The `EmbeddedFileData` path is relative to the `Sources` folder **next to the test class**, uses `\`, and is a verbatim string (`@"Sub\File.cs"`) when it contains a subfolder.
- Test methods for the negative case (no diagnostic): `VerifyCSharpDiagnosticAsync(source)`.
- Test methods for the positive case: `VerifyCSharpDiagnosticAsync(source, Descriptors.<Name>.CreateFor(line, column), ...)` with one `CreateFor` per expected diagnostic.
- **Order of expected diagnostics:** list the `CreateFor` calls in the order the diagnostics appear in the source (by line, then column). 
  The verifier sorts the actual diagnostics by position and compares them with the expected ones by index, so an out-of-order list fails with a misleading "wrong line" message.
- **Message arguments:** `CreateFor(line, column)` with no extra arguments expects the descriptor's `Title` as the message. 
  If the descriptor has a `messageFormat` with placeholders, pass the arguments the analyzer formats into it: `Descriptors.PX1027_ForbiddenFieldsInDacDeclaration.CreateFor(13, 25, "companyId")`.
- **Extra locations:** When the analyzer under test reports `additionalLocations`, arguments representing expected diagnostic locations look like 
  `CreateFor((line, column), (extraLine, extraColumn), args...)`, or specify a list of extra locations.
- **Several source files:** Test method has `[EmbeddedFileData(@"Sub\Derived.cs", @"Sub\Derived.BaseTypes.cs")]` attribute, `(string source, string baseSource)` parameters 
  (one `string` parameter per each additional source file) and the method calls `VerifyCSharpDiagnosticAsync(source, baseSource, ...)` to run the test validation. 
  Only diagnostics in the first file are checked; expected positions refer to the first file.
  `EmbeddedFileData` takes at most three file names as separate arguments, and `VerifyCSharpDiagnosticAsync` takes at most two additional sources as separate arguments. 
  For more files, use the `EmbeddedFileData(string fileName, string[] internalCodeFileNames)` constructor and the `VerifyCSharpDiagnosticAsync(string[] sources, ...)` overload.
- **Code fix:** `[EmbeddedFileData(@"Sub\<ScenarioName>.cs", @"Sub\<ScenarioName>_Expected.cs")]` with `(string source, string expected)` and `VerifyCSharpFixAsync(source, expected)`, 
  grouped in `#region Code Fix Tests`. The verifier applies the fix to every diagnostic in the source until none are left, so `<ScenarioName>_Expected.cs` must contain the code with all of them fixed. 
  For every `<ScenarioName>_Expected.cs`, also add `<ScenarioName>_AfterCodeFix_NoDiagnostic` test method, which runs `VerifyCSharpDiagnosticAsync` on it.
- **Code fix with several actions:** `VerifyCSharpFixAsync` applies the code action with index `codeFixIndex`, 0 by default. When the code fix registers several actions for one diagnostic 
  (read its `RegisterCodeFixesAsync`), test each action you need with its index: `VerifyCSharpFixAsync(source, expected, codeFixIndex: 1)`, with its own `_Expected` file.
- **Compiler errors after a code fix:** `VerifyCSharpFixAsync` fails when the fix introduces compiler diagnostics that the original source doesn't have.

## Naming

- Names of negative unit tests (no diagnostic reported) end with `_NoDiagnostic` suffix.
- Names of positive unit tests (should have diagnostic reported) get no suffix. 
- Never use in test names suffixes `ShouldReportDiagnostic`, `ShouldNotReportDiagnostic` or `ShouldNotShowDiagnostic`. They are too long and redundant.
- Avoid starting test names with the `Test` prefix. The test framework already identifies them as tests, and the prefix adds no information.
- Name tests after the validated scenario: `GraphExtension_InheritingFromAbstractExtension_NoDiagnostic`, `GraphExtension_InheritingFromNonAbstractExtension`, `RegularGraph_InheritanceScenarios_NoDiagnostic`.

## Test Sources

- Location: `Tests\StaticAnalysis\<Folder>\Sources\<SubFolder>\<Scenario>.cs`, usually with `<SubFolder>` named after the test class without `Tests`.
  Files under `Sources` are embedded resources and excluded from compilation automatically: don't edit the `.csproj`.
- Namespace: the test class namespace plus `.Sources`, for example `Acuminator.Tests.Tests.StaticAnalysis.DeclarationAnalysisGraph.Sources`.
- File names of test sources describe the scenario: `SealedGraphExtension.cs`, `NonSealedGraph.cs`, `AbstractGraphExtension.cs`. 
- Code fix tests require pairs of source files: `<ScenarioName>.cs` and `<ScenarioName>_Expected.cs`. The first file `<ScenarioName>.cs` contains the code with the problem before the code fix, 
  and the second file `<ScenarioName>_Expected.cs` contains the code expected after the code fix. `<ScenarioName>_Expected.cs` also can be re-used for negative (`_NoDiagnostic`) test.
- Sometimes, the test for a diagnostic may require additional code sources that are not checked by the analyzer but introduce required types. 
  You can introduce a second file for one diagnostic test: `<ScenarioName>.BaseTypes.cs` or `<ScenarioName>.OtherDeclaration.cs`.
- Keep the code minimal and compilable against `PX.Data` and `PX.Objects`: only the types the scenario needs. Supporting types the scenario can't compile without are fine (a graph for a graph extension to extend, 
  a DAC for a closed generic type). However, declare simple DACs and graphs in the test source instead of using existing business types from `PX.Objects` 
  (such as `SOOrderEntry` or `ARInvoice`). Base types from `PX.Data` (`PXGraph`, `PXGraphExtension`, `IBqlTable`, attributes) are fine. 
  Don't add filler types such as `AnotherGraph` or `AnotherDac` that repeat the same case.
- Don't add redundant code in test sources. Keep tests simple and schematic.
- It can be OK to group 2-3 simple scenarios in one source file. A source used by a positive test may contain several reporting declarations of the same scenario. 
  Don't mix positive and negative scenarios in one source file.
- A set of source files for each unit test must not contain compiler errors. The main source code file for the test with optionally additional source code files must compile successfully.
  For code fix tests each of `<ScenarioName>.cs` and `<ScenarioName>_Expected.cs` files must compile, though they should be checked independently since checking them together will produce compiler errors 
  due to the use of same types.
  The verifier never reports compiler errors in the input sources. To check a source, you can add a temporary test that gets compiler diagnostics with 
  `SolutionBuilder.GetCompilerDiagnosticsAsync(SolutionBuilder.CreateDocument(source))` and asserts that there are no errors, then delete it after the run.
- Write a source file for negative tests as a minimal edit of a positive source that is known to report: keep its supporting types, usings and base types, and change only what turns the diagnostic off.
- **Diagnostic position:** the start of the span the analyzer reports (read the analyzer code to see which node it reports on, such as the identifier, a modifier, or a base type). 
  Lines and columns are 1-based, and a tab counts as one column. Example: in `\tpublic sealed class SealedGraphExtension ...` reported on the `sealed` modifier, 
  the column is 9 (tab = 1, `public ` = 7 characters). Reported on the identifier, the column is 22 (tab = 1, `public sealed class ` = 20 characters). 
  Count all characters before the node on its line, including indentation, and add 1.
  - It is okay to incorrectly calculate the reported line and column, run unit tests, and then use the actual reported line and column in the test. 
    However, it is better to understand the analyzer code and calculate the correct position.
- For partial types, the analyzer decides which part carries the diagnostic. The test usually can check only the first source file provided as an input.
  Check it in the analyzer code and confirm with the test run.
- Diagnostics of other analyzers in the source don't break the test: only the analyzer under test is executed by the test. 
  Other diagnostics reported by the analyzer under test do break it (see Setup for Tests of Analyzers Reporting Several Diagnostics).
  Many existing sources carry `// Acuminator disable once PX1016 ...` comments; they are not incorrect but aren't required.

## Verify

Build the solution and run only the new tests:

```powershell
powershell -ExecutionPolicy Bypass -File .claude\skills\write-acuminator-tests\scripts\Run-AcuminatorTests.ps1 -TestClass <TestClassName>
```

The script uses Visual Studio's MSBuild and vstest.console, because `dotnet test` can't build this net48 project with its VSIX reference. The first build takes several minutes; later runs take 1-2 minutes. 
Use a long command timeout (10 minutes). 

The build needs the git-ignored `lib` folder with the Acumatica `PX.*.dll` files at the repository root. If there are no Acumatica dlls in the `lib` folder, 
then report this to the user and stop the skill execution.

Use `-NoBuild` to re-run without building, and `-Filter "<vstest filter>"` for a custom filter. Without `-TestClass` and `-Filter` the script runs all tests. 
The script fails when the filter matches no tests: check the class name, and don't use `-NoBuild` after adding a test class.

### Process Test Failures

When a test fails:
- **Wrong line or column:** the failure message shows the actual position. Before you change the expectation, check that the actual position is the node the analyzer should report on. 
  If it isn't, the source or your understanding of the analyzer is wrong.
- **Wrong message:** add or correct the `CreateFor` message arguments.
- **Missing diagnostic:** first look for a compile error in the source (a misspelled type or member, a missing `using`), because compile errors aren't reported. 
  Then check that the scenario does what you think. Fix the source, or report it to the user as a possible analyzer bug.
- **Unexpected diagnostic:** the scenario doesn't do what you think. Fix the source, or report it to the user as a possible analyzer bug. Never delete expectations just to make a test pass.
- **Code fix output differs:** update `<ScenarioName>_Expected.cs` test source file only if the actual output is correct. Whitespace and line breaks must match exactly.

Report the final pass/fail counts to the user.

## Common Mistakes

| Mistake | Fix |
|---|---|
| `Descriptors.PX1113.CreateFor(...)` | Use the full property name: `Descriptors.PX1113_SealedGraphsAndGraphExtensions` |
| Message mismatch: expected the title | The descriptor has a `messageFormat`: pass message arguments to `CreateFor` |
| "Can't find the source text with Resource ID" | The file isn't in the `Sources` folder next to the test class, or the path or file name in `EmbeddedFileData` is wrong |
| `"Sub\File.cs"` without `@` | Verbatim string for paths with subfolders |
| `public async Task X(...) => await ...` | `public Task X(...) => VerifyCSharpDiagnosticAsync(...)` |
| Code fix tests in a `DiagnosticVerifier` class | No code fix exists: test diagnostics only |
| No `_AfterCodeFix_NoDiagnostic` test for an `_Expected` file | Add one for every `_Expected` file |
| Expected positions taken blindly from the failure output | Check the reported node first |
| `CreateFor` calls not in source order | List expected diagnostics in the order they appear in the source |
| Severity mismatch in a non-ISV test class | Expect the `_NonISV` descriptor when one exists |
| Second code fix action tested without an index | Pass `codeFixIndex` to `VerifyCSharpFixAsync` |
| `_NoDiagnostic` source with a typo passes | Compile errors aren't reported: derive negative sources from a reporting positive source |
| Analyzer methods made `virtual` to stub them | Never change the analyzer: use it as it is with sources that trigger only the tested diagnostic |
| Test claimed to work without running it | Run `Run-AcuminatorTests.ps1` |