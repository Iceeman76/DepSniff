<div align="center">
  <img src="assets/depsniff-social-preview.png" alt="DepSniff logo with a detective holding a magnifying glass" width="1040" />
</div>

| Package | NuGet |
| :--- | :--- |
| Microsoft.Build | [![NuGet](https://img.shields.io/nuget/v/Microsoft.Build.svg)](https://www.nuget.org/packages/Microsoft.Build/) |
| Microsoft.Build.Locator | [![NuGet](https://img.shields.io/nuget/v/Microsoft.Build.Locator.svg)](https://www.nuget.org/packages/Microsoft.Build.Locator/) |
| Microsoft.CodeAnalysis.CSharp.Workspaces | [![NuGet](https://img.shields.io/nuget/v/Microsoft.CodeAnalysis.CSharp.Workspaces.svg)](https://www.nuget.org/packages/Microsoft.CodeAnalysis.CSharp.Workspaces/) |
| Microsoft.CodeAnalysis.Workspaces.MSBuild | [![NuGet](https://img.shields.io/nuget/v/Microsoft.CodeAnalysis.Workspaces.MSBuild.svg)](https://www.nuget.org/packages/Microsoft.CodeAnalysis.Workspaces.MSBuild/) |
| Spectre.Console | [![NuGet](https://img.shields.io/nuget/v/Spectre.Console.svg)](https://www.nuget.org/packages/Spectre.Console/) |
| Spectre.Console.Cli | [![NuGet](https://img.shields.io/nuget/v/Spectre.Console.Cli.svg)](https://www.nuget.org/packages/Spectre.Console.Cli/) |

# DepSniff 🕵️‍♂️

**DepSniff** analyzes C# project dependencies from the command line or a Windows desktop app. It finds NuGet packages and project references that are already available transitively or appear to be unused in your source code. The CLI and desktop app use the same analysis in `DepSniff.Core`.

## Features

- 📂 **Project and solution support**: Works with C# projects (`.csproj`) and both Visual Studio solution formats (`.sln` and `.slnx`).
- 🔗 **Redundancy Detection**: Identifies NuGet packages and project references that are explicitly added but already inherited transitively.
- 🔍 **Usage Analysis**: Uses Roslyn and MSBuildWorkspace to identify assembly references used by the C# compiler, including aliases, attributes, extension methods and conditional compilation across target frameworks.
- 📊 **Clear Reporting**: Generates easy-to-read tables using [Spectre.Console](https://spectreconsole.net/) to show the status of each dependency.
- 🛠️ **Built on .NET 11**: Loads projects with the installed .NET SDK and analyzes their compilations without emitting application binaries.

## Prerequisites

- [.NET 11.0 SDK](https://dotnet.microsoft.com/download/dotnet/11.0).

MSBuild is loaded from the installed SDK at runtime.

## Installation

Currently, DepSniff can be run directly from the source.

```powershell
# Clone the repository
git clone https://github.com/Iceeman76/DepSniff.git
cd DepSniff

# Build the project
dotnet build
```

## Usage

### Windows desktop

```powershell
dotnet run --project DepSniff.Wpf
```

Restore the project or solution you want to analyze with `dotnet restore <PATH_TO_PROJECT_OR_SOLUTION>`. In the app, choose a `.csproj`, `.sln` or `.slnx` file with **Browse**, then select **Analyze**.

Select a project to see its compiler usage, transitive candidates and analysis warnings in **Report**. **Dependency Graph** shows the selected project's direct project and NuGet references and the analyzed projects that reference it. Click a project node to follow its references. Dashed amber arrows mark direct references that are also reachable transitively.

### Command line

Run DepSniff by pointing it to a solution or project file:

```powershell
dotnet run --project DepSniff -- <PATH_TO_PROJECT_OR_SOLUTION>
```

First run `dotnet restore <PATH_TO_PROJECT_OR_SOLUTION>` for the target being analyzed. DepSniff reads the restored `project.assets.json` files and warns if they are missing or unreadable. Referenced projects are followed even when they are not listed in the solution or the input is a single `.csproj`.

If you run it without arguments, it searches for a single `.csproj`, `.sln` or `.slnx` file in the current directory:

```powershell
dotnet run --project DepSniff
```

### Example Output

![DepSniff CLI showing compiler usage and transitive dependencies](example-cli.png)

### Understanding the Results

The Usage column reports compiler analysis:

- ✅ **Used (compiler verified)**: The compiler uses an assembly supplied by the dependency in at least one target framework.
- ⚠️ **No compiler usage found**: The dependency supplies compile assemblies, but none are used by the analyzed compilations.
- ⚠️ **No compile assets (review build/runtime)**: The package supplies no compile assemblies for the analyzed targets. It may provide essential analyzers, build targets or runtime assets.
- ⚠️ **Unknown (analysis incomplete)**: A project could not be loaded, contains compilation errors, has missing restore data, or its references could not be mapped reliably. Diagnostics explain project loading and compilation failures.

The separate Transitive via column identifies other direct references through which a dependency is reachable. Package candidates must be reachable in every restored target containing that package. A used dependency can also be transitively available.

### Limitations

Usage analysis uses Roslyn's [GetUsedAssemblyReferences](https://learn.microsoft.com/en-us/dotnet/api/microsoft.codeanalysis.compilation.getusedassemblyreferences) API and maps compile assembly paths to packages using NuGet restore data. Project references are matched by assembly identity. Comments, string literals and unused namespace imports do not count as usage. Removing a reference can make an unused import fail to compile, so remove the unused import as well.

Compiler usage cannot establish runtime use through reflection, dynamic loading or plugin discovery. A package can be essential for build targets, analyzers or source generators even if none of its compile assemblies are used. MSBuildWorkspace loads design-time compilations and may not reproduce every custom build or generator setup. Projects with compilation errors are reported as unknown, with no text-search fallback.

Transitive reachability does not prove a reference can be removed: direct references can pin versions or carry `PrivateAssets`, `IncludeAssets` and `ExcludeAssets` metadata. Project reference conditions and transitive-reference settings can also affect availability. Review candidates individually, restore again, then build and test all target frameworks after changing references.

Analysis uses the default build configuration and the existing restore results. Restore again after changing dependencies or build properties; stale assets cannot establish whether a reference is still available.

## Development

```powershell
dotnet build --configuration Release
dotnet test --configuration Release --no-build
```

The NUnit regression suite covers dependency cycles, multiple target frameworks, solution parsing, compiler usage, evaluated source items and missing restore data. Semantic integration tests build local fixture packages and restore from a local feed. CI builds and runs the tests on Windows and Linux with .NET 11.
