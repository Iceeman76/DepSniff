using DotNetLab.DepSniff.Models;
using Microsoft.Build.Locator;

namespace DotNetLab.DepSniff.Services;

public sealed class DepSniffAnalysis
{
    private static readonly Lock InitializationLock = new();

    public static bool IsSupportedFile(string path) => IsSolution(path) || path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);

    public static void InitializeMSBuild()
    {
        lock (InitializationLock)
        {
            if (MSBuildLocator.IsRegistered is false)
            {
                MSBuildLocator.RegisterDefaults();
            }
        }
    }

    public async Task<AnalysisReport> AnalyzeAsync(string path, Action<string>? onProgress = null, CancellationToken cancellationToken = default)
    {
        var fullPath = Path.GetFullPath(path);

        if (IsSupportedFile(fullPath) is false)
        {
            throw new ArgumentException("Only .csproj, .sln and .slnx files are supported.", nameof(path));
        }

        InitializeMSBuild();
        cancellationToken.ThrowIfCancellationRequested();

        var dependencyAnalyzer = new DependencyAnalyzer();
        var usageAnalyzer = new SemanticUsageAnalyzer();
        var projects = IsSolution(fullPath) ? dependencyAnalyzer.AnalyzeSolution(fullPath, ReportProgress) : dependencyAnalyzer.AnalyzeProjects([fullPath], ReportProgress);
        var reports = new List<ProjectReport>(projects.Count);
        var pathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

        foreach (var project in projects)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await usageAnalyzer.AnalyzeAsync(project, ReportProgress, cancellationToken).ConfigureAwait(false);

            var redundantPackages = DependencyAnalyzer.FindRedundantPackages(project).ToDictionary(item => item.Name, item => item.Source, StringComparer.OrdinalIgnoreCase);
            var redundantProjects = dependencyAnalyzer.FindRedundantReferences(project, projects).ToDictionary(item => item.Name, item => item.Source, pathComparer);
            var packages = project.Packages.Select(package => new DependencyReport(package.Name, package.Version, null, package.Usage, redundantPackages.GetValueOrDefault(package.Name)));
            var references = project.ProjectReferences.Select(reference => new DependencyReport(Path.GetFileNameWithoutExtension(reference.Path), null, reference.Path, reference.Usage, redundantProjects.GetValueOrDefault(reference.Path)));
            reports.Add(new ProjectReport(project.Name, project.Path, project.TargetFrameworks.ToArray(), project.Warnings.ToArray(), packages.Concat(references).ToArray()));
        }

        return new AnalysisReport(fullPath, reports.AsReadOnly());

        void ReportProgress(string message)
        {
            cancellationToken.ThrowIfCancellationRequested();
            onProgress?.Invoke(message);
        }
    }

    private static bool IsSolution(string path) => path.EndsWith(".sln", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase);
}
