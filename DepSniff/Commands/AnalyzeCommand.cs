using System.ComponentModel;
using DotNetLab.DepSniff.Models;
using DotNetLab.DepSniff.Services;
using Spectre.Console;
using Spectre.Console.Cli;

namespace DotNetLab.DepSniff.Commands;

public sealed class AnalyzeCommand : AsyncCommand<AnalyzeCommand.Settings>
{
    public sealed class Settings : CommandSettings
    {
        [CommandArgument(0, "[PROJECT_OR_SOLUTION]")]
        [Description("Path to a .csproj, .sln or .slnx file. If omitted, searches for a single supported file in the current directory.")]
        public string? Path { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        var path = string.IsNullOrWhiteSpace(settings.Path) ? Directory.GetCurrentDirectory() : settings.Path;

        if (Directory.Exists(path))
        {
            var files = Directory.GetFiles(path).Where(DepSniffAnalysis.IsSupportedFile).Order(StringComparer.OrdinalIgnoreCase).ToList();

            if (files.Count == 0)
            {
                AnsiConsole.MarkupLine($"[red]Error:[/] No .csproj, .sln or .slnx file found in [yellow]{Markup.Escape(path)}[/].");

                return 1;
            }

            if (files.Count > 1)
            {
                AnsiConsole.MarkupLine($"[red]Error:[/] Multiple .csproj, .sln or .slnx files found in [yellow]{Markup.Escape(path)}[/]. Please specify which one to analyze.");

                foreach (var file in files)
                {
                    AnsiConsole.WriteLine($"  - {Path.GetFileName(file)}");
                }

                return 1;
            }

            path = files[0];
            AnsiConsole.MarkupLine($"Using file: [green]{Markup.Escape(path)}[/]");
        }

        if (File.Exists(path) is false)
        {
            AnsiConsole.MarkupLine($"[red]Error:[/] File [yellow]{Markup.Escape(path)}[/] not found.");

            return 1;
        }

        if (DepSniffAnalysis.IsSupportedFile(path) is false)
        {
            AnsiConsole.MarkupLine("[red]Error:[/] Only .csproj, .sln and .slnx files are supported.");

            return 1;
        }

        var analyzer = new DepSniffAnalysis();
        var report = await AnsiConsole.Status().Spinner(Spinner.Known.Dots).StartAsync("Analyzing...", status => analyzer.AnalyzeAsync(path, message => status.Status(Markup.Escape(message)), cancellationToken));

        if (report.Projects.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No projects found to analyze.[/]");

            return 0;
        }

        AnsiConsole.WriteLine("Usage is determined by the C# compiler. Transitive references are removal candidates; verify versions, build assets and all target frameworks before removing them.");

        foreach (var project in report.Projects)
        {
            var table = new Table().AddColumn("Type").AddColumn("Name").AddColumn("Version").AddColumn("Usage").AddColumn("Transitive via");

            foreach (var dependency in project.Dependencies)
            {
                var type = dependency.ProjectPath is null ? "NuGet" : "Project";
                table.AddRow(type, Markup.Escape(dependency.Name), Markup.Escape(dependency.Version ?? "-"), FormatUsage(dependency.Usage), Markup.Escape(dependency.TransitiveVia ?? "-"));
            }

            AnsiConsole.WriteLine();
            AnsiConsole.MarkupLine($"  Project: [green]{Markup.Escape(project.Name)}[/]");

            foreach (var warning in project.Warnings)
            {
                AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(warning)}[/]");
            }

            AnsiConsole.Write(table);
        }

        return 0;
    }

    private static string FormatUsage(DependencyUsage usage) => usage switch
    {
        DependencyUsage.Used => "[green]Used (compiler verified)[/]",
        DependencyUsage.NotUsed => "[yellow]No compiler usage found[/]",
        DependencyUsage.NoCompileAssets => "[yellow]No compile assets (review build/runtime)[/]",
        _ => "[yellow]Unknown (analysis incomplete)[/]"
    };
}
