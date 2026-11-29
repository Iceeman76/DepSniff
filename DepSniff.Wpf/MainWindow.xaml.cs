using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DotNetLab.DepSniff.Models;
using DotNetLab.DepSniff.Services;
using DotNetLab.DepSniff.Wpf.Services;
using Microsoft.Win32;

namespace DotNetLab.DepSniff.Wpf;

public sealed partial class MainWindow : Window
{
    private readonly DepSniffAnalysis analyzer = new();
    private CancellationTokenSource? activeAnalysis;

    public MainWindow() => InitializeComponent();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowThemeService.ApplyCaption(this);
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose a project or solution",
            Filter = "Projects and solutions (*.csproj;*.sln;*.slnx)|*.csproj;*.sln;*.slnx|C# projects (*.csproj)|*.csproj|Solutions (*.sln;*.slnx)|*.sln;*.slnx"
        };

        if (dialog.ShowDialog(this) is true)
        {
            InputPath.Text = dialog.FileName;
        }
    }

    private async void Analyze_Click(object sender, RoutedEventArgs e)
    {
        if (activeAnalysis is not null)
        {
            activeAnalysis.Cancel();
            AnalyzeButton.IsEnabled = false;
            SetStatus("Cancelling analysis…", "SecondaryTextBrush");

            return;
        }

        var path = InputPath.Text.Trim().Trim('"');

        if (DepSniffAnalysis.IsSupportedFile(path) is false)
        {
            SetStatus("Choose a .csproj, .sln or .slnx file.", "ErrorBrush");
            InputPath.Focus();

            return;
        }

        if (File.Exists(path) is false)
        {
            SetStatus("The project or solution file could not be found.", "ErrorBrush");
            InputPath.Focus();

            return;
        }

        using var cancellation = new CancellationTokenSource();
        activeAnalysis = cancellation;
        SetAnalyzing(true);
        SetStatus("Analyzing…", "AccentBrush");
        var progress = new Progress<string>(message =>
        {
            if (activeAnalysis == cancellation && cancellation.IsCancellationRequested is false)
            {
                SetStatus(message, "AccentBrush");
            }
        });

        try
        {
            var report = await Task.Run(() => analyzer.AnalyzeAsync(path, ((IProgress<string>)progress).Report, cancellation.Token), cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            ShowReport(report);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            SetStatus("Analysis cancelled.", "SecondaryTextBrush");
        }
        catch (Exception exception)
        {
            SetStatus($"Analysis failed. {exception.Message}", "ErrorBrush");
        }
        finally
        {
            activeAnalysis = null;
            SetAnalyzing(false);
        }
    }

    private void SetAnalyzing(bool isAnalyzing)
    {
        AnalysisProgress.IsIndeterminate = isAnalyzing;
        AnalysisProgress.Visibility = isAnalyzing ? Visibility.Visible : Visibility.Collapsed;
        InputPath.IsReadOnly = isAnalyzing;
        BrowseButton.IsEnabled = isAnalyzing is false;
        AnalyzeButton.IsEnabled = true;
        AnalyzeButton.IsDefault = isAnalyzing is false;
        AnalyzeButton.Content = isAnalyzing ? "_Cancel" : "_Analyze";
    }

    private void SetStatus(string message, string brushKey)
    {
        StatusText.Text = message;
        StatusText.SetResourceReference(ForegroundProperty, brushKey);
    }

    private void ShowReport(AnalysisReport report)
    {
        var dependencies = report.Projects.SelectMany(project => project.Dependencies).ToArray();
        ProjectCount.Text = report.Projects.Count.ToString();
        ReferenceCount.Text = dependencies.Length.ToString();
        UnusedCount.Text = dependencies.Count(dependency => dependency.Usage is DependencyUsage.NotUsed).ToString();
        TransitiveCount.Text = dependencies.Count(dependency => dependency.TransitiveVia is not null).ToString();
        var hasProjects = report.Projects.Count > 0;
        Summary.Visibility = hasProjects ? Visibility.Visible : Visibility.Collapsed;
        Results.Visibility = Summary.Visibility;
        ProjectList.ItemsSource = report.Projects;
        ProjectList.SelectedIndex = hasProjects ? 0 : -1;
        SetStatus(hasProjects ? $"Report for {report.InputPath}" : $"No C# projects found in {report.InputPath}.", "SecondaryTextBrush");
    }

    private void ProjectList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ProjectList.SelectedItem is not ProjectReport project)
        {
            return;
        }

        ProjectTitle.Text = project.Name;
        ProjectDetails.Text = string.Join("  ·  ", project.TargetFrameworks.Where(framework => string.IsNullOrWhiteSpace(framework) is false).Append(project.Path));
        Dependencies.ItemsSource = project.Dependencies.Select(dependency => new DependencyRow(dependency)).ToArray();
        EmptyDependencies.Visibility = project.Dependencies.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Warnings.ItemsSource = project.Warnings;
        Diagnostics.Header = project.Warnings.Count == 1 ? "1 analysis warning" : $"{project.Warnings.Count} analysis warnings";
        Diagnostics.Visibility = project.Warnings.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Diagnostics.IsExpanded = false;
        RenderGraph(project);
    }

    private void ShowPackages_Click(object sender, RoutedEventArgs e)
    {
        if (ProjectList.SelectedItem is ProjectReport project)
        {
            RenderGraph(project);
        }
    }

    private void RenderGraph(ProjectReport project)
    {
        DependencyGraph.Draw(GraphCanvas, project, (IReadOnlyList<ProjectReport>)ProjectList.ItemsSource, ShowPackages.IsChecked is true, selected => ProjectList.SelectedItem = selected);
        GraphScroller.ScrollToHome();
    }

    protected override void OnClosed(EventArgs e)
    {
        activeAnalysis?.Cancel();
        base.OnClosed(e);
    }

    private sealed class DependencyRow(DependencyReport dependency)
    {
        public string Type => dependency.ProjectPath is null ? "NuGet" : "Project";
        public string Name => dependency.Name;
        public string Version => dependency.Version ?? "—";
        public DependencyUsage Usage => dependency.Usage;
        public string TransitiveVia => dependency.TransitiveVia ?? "—";
        public string UsageLabel => Usage switch
        {
            DependencyUsage.Used => "Used (compiler verified)",
            DependencyUsage.NotUsed => "No compiler usage found",
            DependencyUsage.NoCompileAssets => "No compile assets (review build/runtime)",
            _ => "Unknown (analysis incomplete)"
        };
    }
}
