<#
.SYNOPSIS
	Builds the Acuminator solution with Visual Studio MSBuild and runs the tests with vstest.console.

.DESCRIPTION
	The script locates a Visual Studio installation with the "Visual Studio extension development" workload
	through vswhere, builds src\Acuminator.sln and runs the tests that match the filter.
	Without -TestClass and -Filter it runs all tests.
	The script fails when the filter matches no tests.

.PARAMETER TestClass
	Name of the test class (or any part of a fully qualified test name) to run.
	Translated into the vstest filter "FullyQualifiedName~<TestClass>".

.PARAMETER Filter
	Raw vstest /TestCaseFilter expression. Overrides TestClass.

.PARAMETER Configuration
   Optional build configuration. Debug by default.

.PARAMETER NoBuild
	Optional switch to skip the build and run the tests from the existing assembly.

.EXAMPLE
	powershell -ExecutionPolicy Bypass -File .claude\skills\write-acuminator-tests\scripts\Run-AcuminatorTests.ps1 -TestClass SealedGraphsAndGraphExtensionsTests

.EXAMPLE
	powershell -ExecutionPolicy Bypass -File .claude\skills\write-acuminator-tests\scripts\Run-AcuminatorTests.ps1
	Runs all tests.

.NOTES
	Acuminator.Tests targets net48 and references the VSIX project, so "dotnet test" cannot build it.
#>
[CmdletBinding()]
param(
	[string]$TestClass,
	[string]$Filter,
	[string]$Configuration = "Debug",
	[switch]$NoBuild
)

$ErrorActionPreference = "Stop"
#-----------------------------------------------------------------------------------------------------------------------
function Get-RepositoryRoot
{
	# $PSScriptRoot is empty when the script text runs outside a script file,
	# for example as a selection run with F8 in PowerShell ISE or VS Code, or when it is pasted into a console.
	if (-not [string]::IsNullOrWhiteSpace($PSScriptRoot))
	{
		$relateiveRepositoryRootFromScript = Join-Path $PSScriptRoot "..\..\..\.."
		$repositoryRootFromScript = (Resolve-Path $relateiveRepositoryRootFromScript).Path

		return $repositoryRootFromScript
	}

	# Fall back to the first folder at or above the current location that contains the Acuminator solution.
	$searchDirectory = (Get-Location).ProviderPath

	while (-not [string]::IsNullOrEmpty($searchDirectory))
	{
		$solutionPath = Join-Path $searchDirectory "src\Acuminator.sln"

		if (Test-Path $solutionPath)
		{
			return $searchDirectory
		}

		$searchDirectory = Split-Path $searchDirectory -Parent
	}

	throw "Cannot find the Acuminator repository: `$PSScriptRoot is empty and no folder at or above '$(Get-Location)' contains src\Acuminator.sln. Run the script as a file, or run it from inside the repository."
}


# ----------------------------------------------------------------------------------------------------------------------------
$repositoryRoot = Get-RepositoryRoot
$solutionPath = Join-Path $repositoryRoot "src\Acuminator.sln"

if (-not (Test-Path $solutionPath))
{
	throw "Solution not found: $solutionPath"
}

$vswherePath = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"

if (-not (Test-Path $vswherePath))
{
	throw "vswhere.exe not found: $vswherePath. Install Visual Studio with the 'Visual Studio extension development' workload."
}

# The extension workload is required because the test project references Acuminator.Vsix.
# Without the -requires filter vswhere may return unrelated products such as SQL Server Management Studio.
$visualStudioPath = & $vswherePath -latest -prerelease -products * `
								   -requires Microsoft.VisualStudio.Workload.VisualStudioExtension `
								   -property installationPath

if ([string]::IsNullOrWhiteSpace($visualStudioPath))
{
	throw "No Visual Studio installation with the 'Visual Studio extension development' workload was found."
}

$msbuildPath = Join-Path $visualStudioPath "MSBuild\Current\Bin\MSBuild.exe"
$vstestPath = Join-Path $visualStudioPath "Common7\IDE\Extensions\TestPlatform\vstest.console.exe"

if (-not (Test-Path $vstestPath))
{
	throw "vstest.console.exe not found: $vstestPath. Install the 'Testing tools core features' component in the Visual Studio installation at $visualStudioPath."
}

if (-not $NoBuild)
{
	if (-not (Test-Path $msbuildPath))
	{
		throw "MSBuild.exe not found: $msbuildPath. Check the MSBuild component of the Visual Studio installation at $visualStudioPath."
	}

	$platformLibraryPath = Join-Path $repositoryRoot "lib\PX.Data.dll"

	if (-not (Test-Path $platformLibraryPath))
	{
		throw "Acumatica reference DLLs not found: $platformLibraryPath. The git-ignored 'lib' folder must contain PX.*.dll files."
	}

	Write-Host "Building $solutionPath ($Configuration) with $msbuildPath"

	& $msbuildPath $solutionPath /restore /m /nodeReuse:false /nologo /verbosity:minimal /clp:ErrorsOnly `
				   "/p:Configuration=$Configuration"

	if ($LASTEXITCODE -ne 0)
	{
		throw "Build failed with exit code $LASTEXITCODE."
	}
}

$testAssemblyPath = Join-Path $repositoryRoot "src\Acuminator\Acuminator.Tests\bin\$Configuration\net48\Acuminator.Tests.dll"

if (-not (Test-Path $testAssemblyPath))
{
	throw "Test assembly not found: $testAssemblyPath"
}

$testCaseFilter = $Filter

if ([string]::IsNullOrWhiteSpace($testCaseFilter) -and -not [string]::IsNullOrWhiteSpace($TestClass))
{
	$testCaseFilter = "FullyQualifiedName~$TestClass"
}

$vstestArguments = @($testAssemblyPath, "/logger:console;verbosity=normal")

if ([string]::IsNullOrWhiteSpace($testCaseFilter))
{
	Write-Host "Running all tests"
}
else
{
	Write-Host "Running tests with filter: $testCaseFilter"

	$vstestArguments += "/TestCaseFilter:$testCaseFilter"
}

# Without TreatNoTestsAsError vstest.console exits with 0 when the filter matches no tests,
# for example after a typo in the test class name or with -NoBuild and a stale assembly.
# The "--" separator must be a separate argument: vstest.console rejects "--RunConfiguration..." as one invalid argument 
# because it actaully accepts an array of arguments. That what @( ... ) does, it's array literal syntax in PS.
$vstestArguments += @("--", "RunConfiguration.TreatNoTestsAsError=true")

& $vstestPath @vstestArguments

exit $LASTEXITCODE
