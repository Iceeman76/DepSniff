using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using DotNetLab.DepSniff.Models;

namespace DotNetLab.DepSniff.Wpf;

internal static class DependencyGraph
{
    private const double Padding = 18;
    private const double NodeWidth = 218;
    private const double NodeHeight = 38;
    private const double ColumnGap = 58;
    private const double RowGap = 12;
    private const double FirstRow = 50;

    public static void Draw(Canvas canvas, ProjectReport project, IReadOnlyList<ProjectReport> projects, bool showPackages, Action<ProjectReport> selectProject)
    {
        var projectsByPath = projects.ToDictionary(item => item.Path, StringComparer.OrdinalIgnoreCase);
        var consumers = projects
            .SelectMany(item => item.Dependencies.Where(reference => string.Equals(reference.ProjectPath, project.Path, StringComparison.OrdinalIgnoreCase)).Select(reference => (Project: item, Reference: reference)))
            .OrderBy(item => item.Project.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var dependencies = project.Dependencies
            .Where(item => showPackages || item.ProjectPath is not null)
            .OrderBy(item => item.ProjectPath is null)
            .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        canvas.Children.Clear();
        var selectedX = consumers.Length == 0 ? Padding : Padding + NodeWidth + ColumnGap;
        var dependenciesX = selectedX + NodeWidth + ColumnGap;
        var rowCount = Math.Max(1, Math.Max(consumers.Length, dependencies.Length));
        var selected = new Point(selectedX, RowTop(Math.Min(1, (rowCount - 1) / 2.0)));
        canvas.Width = (dependencies.Length == 0 ? selectedX : dependenciesX) + NodeWidth + Padding;
        canvas.Height = RowTop(rowCount - 1) + NodeHeight + Padding;

        AddHeading(canvas, "Selected project", selectedX);
        AddNode(canvas, selected, project.Name, project.Path, "AccentBrush", null);

        if (consumers.Length > 0)
        {
            AddHeading(canvas, "Referenced by", Padding);

            for (var index = 0; index < consumers.Length; index++)
            {
                var (consumer, reference) = consumers[index];
                var position = new Point(Padding, RowTop(index));
                AddEdge(canvas, position, selected, reference, "AccentBrush");
                AddNode(canvas, position, consumer.Name, consumer.Path, "AccentBrush", () => selectProject(consumer));
            }
        }

        if (dependencies.Length == 0)
        {
            AddHeading(canvas, showPackages ? "No direct dependencies" : "No direct project references", selectedX, canvas.Height - Padding + 3);
            canvas.Height += 25;

            return;
        }

        AddHeading(canvas, "Direct dependencies", dependenciesX);

        for (var index = 0; index < dependencies.Length; index++)
        {
            var dependency = dependencies[index];
            var position = new Point(dependenciesX, RowTop(index));
            var brushKey = dependency.ProjectPath is null ? "VioletBrush" : "AccentBrush";
            var referencedProject = dependency.ProjectPath is null ? null : projectsByPath.GetValueOrDefault(dependency.ProjectPath);
            var tooltip = dependency.ProjectPath ?? $"{dependency.Name} {dependency.Version}";
            AddEdge(canvas, selected, position, dependency, brushKey);
            AddNode(canvas, position, dependency.Name, tooltip, brushKey, referencedProject is null ? null : () => selectProject(referencedProject));
        }
    }

    private static double RowTop(double index) => FirstRow + index * (NodeHeight + RowGap);

    private static void AddHeading(Canvas canvas, string text, double left, double top = Padding)
    {
        var heading = new TextBlock { Text = text, FontWeight = FontWeights.SemiBold };
        heading.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        Place(canvas, heading, new Point(left, top));
    }

    private static void AddNode(Canvas canvas, Point position, string name, string tooltip, string brushKey, Action? select)
    {
        var label = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold };
        label.SetResourceReference(TextBlock.ForegroundProperty, brushKey);

        if (select is null)
        {
            var node = new Border
            {
                Child = label,
                Width = NodeWidth,
                Height = NodeHeight,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 0, 12, 0),
                ToolTip = tooltip
            };
            node.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
            node.SetResourceReference(Border.BorderBrushProperty, brushKey);
            Place(canvas, node, position);

            return;
        }

        var button = new Button
        {
            Content = label,
            Width = NodeWidth,
            Height = NodeHeight,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            ToolTip = tooltip
        };
        button.SetResourceReference(Control.BorderBrushProperty, brushKey);
        button.Click += (_, _) => select();
        Place(canvas, button, position);
    }

    private static void AddEdge(Canvas canvas, Point from, Point to, DependencyReport reference, string brushKey)
    {
        var start = new Point(from.X + NodeWidth, from.Y + NodeHeight / 2);
        var end = new Point(to.X - 2, to.Y + NodeHeight / 2);
        var controlX = (start.X + end.X) / 2;
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(start, false, false);
            context.BezierTo(new Point(controlX, start.Y), new Point(controlX, end.Y), end, true, false);
        }
        geometry.Freeze();

        var isTransitive = reference.TransitiveVia is not null;
        var edge = new Path { Data = geometry, StrokeThickness = 1.5 };
        var arrow = new Polygon { Points = [end, new Point(end.X - 7, end.Y - 4), new Point(end.X - 7, end.Y + 4)], IsHitTestVisible = false };

        if (isTransitive)
        {
            brushKey = "WarningBrush";
            edge.StrokeDashArray = [4, 3];
            edge.ToolTip = $"Transitive via {reference.TransitiveVia}";
        }

        edge.SetResourceReference(Shape.StrokeProperty, brushKey);
        arrow.SetResourceReference(Shape.FillProperty, brushKey);
        canvas.Children.Add(edge);
        canvas.Children.Add(arrow);
    }

    private static void Place(Canvas canvas, FrameworkElement element, Point position)
    {
        Canvas.SetLeft(element, position.X);
        Canvas.SetTop(element, position.Y);
        canvas.Children.Add(element);
    }
}
