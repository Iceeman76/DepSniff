namespace DotNetLab.DepSniff.Models;

public sealed record AnalysisReport(string InputPath, IReadOnlyList<ProjectReport> Projects);

public sealed record ProjectReport(string Name, string Path, IReadOnlyList<string> TargetFrameworks, IReadOnlyList<string> Warnings, IReadOnlyList<DependencyReport> Dependencies);

public sealed record DependencyReport(string Name, string? Version, string? ProjectPath, DependencyUsage Usage, string? TransitiveVia);
