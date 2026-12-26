using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Panda.Converters;
using Panda.Core.ViewModels;

namespace Panda.Controls;

public sealed class LineChart : FrameworkElement
{
    public static readonly DependencyProperty SeriesProperty = DependencyProperty.Register(
        nameof(Series), typeof(IReadOnlyList<ChartSeries>), typeof(LineChart), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LabelsProperty = DependencyProperty.Register(
        nameof(Labels), typeof(IReadOnlyList<string>), typeof(LineChart), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LabelBrushProperty = DependencyProperty.Register(
        nameof(LabelBrush), typeof(Brush), typeof(LineChart), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GridBrushProperty = DependencyProperty.Register(
        nameof(GridBrush), typeof(Brush), typeof(LineChart), new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double LeftPadding = 40;
    private const double RightPadding = 14;
    private const double TopPadding = 10;
    private const double BottomPadding = 26;
    private const double FontSize = 11.5;
    private const int GridLines = 4;
    private const int MaxLabels = 7;
    private const int MaxDots = 16;

    private static readonly Typeface LabelTypeface = new("Segoe UI");
    private static readonly double[] NiceSteps = [1, 2, 2.5, 5, 10];

    public IReadOnlyList<ChartSeries>? Series
    {
        get => (IReadOnlyList<ChartSeries>?)GetValue(SeriesProperty);
        set => SetValue(SeriesProperty, value);
    }

    public IReadOnlyList<string>? Labels
    {
        get => (IReadOnlyList<string>?)GetValue(LabelsProperty);
        set => SetValue(LabelsProperty, value);
    }

    public Brush LabelBrush
    {
        get => (Brush)GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    public Brush GridBrush
    {
        get => (Brush)GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);

        var series = Series ?? [];
        var count = series.Count == 0 ? 0 : series.Max(item => item.Values.Count);
        var plot = new Rect(
            LeftPadding,
            TopPadding,
            Math.Max(0, ActualWidth - LeftPadding - RightPadding),
            Math.Max(0, ActualHeight - TopPadding - BottomPadding));
        if (count == 0 || plot.Width <= 0 || plot.Height <= 0)
        {
            return;
        }

        var step = FindStep(series.SelectMany(item => item.Values).DefaultIfEmpty(0).Max());
        var top = step * GridLines;

        DrawGrid(drawingContext, plot, step);
        DrawLabels(drawingContext, plot, count);

        foreach (var item in series)
        {
            DrawSeries(drawingContext, plot, item, count, top);
        }
    }

    private static double FindStep(double highest)
    {
        var raw = Math.Max(highest, GridLines) / GridLines;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        return NiceSteps.Select(nice => nice * magnitude).First(candidate => candidate >= raw - 1e-9);
    }

    private static double HorizontalPosition(Rect plot, int index, int count) =>
        count == 1 ? plot.Left + (plot.Width / 2) : plot.Left + (plot.Width * index / (count - 1));

    private void DrawGrid(DrawingContext drawingContext, Rect plot, double step)
    {
        var pen = new Pen(GridBrush, 1);
        for (var line = 0; line <= GridLines; line++)
        {
            var y = Math.Round(plot.Bottom - (plot.Height * line / GridLines)) + 0.5;
            drawingContext.DrawLine(pen, new Point(plot.Left, y), new Point(plot.Right, y));

            var text = CreateText((step * line).ToString("0.#", CultureInfo.CurrentCulture));
            drawingContext.DrawText(text, new Point(plot.Left - text.Width - 8, y - (text.Height / 2)));
        }
    }

    private void DrawLabels(DrawingContext drawingContext, Rect plot, int count)
    {
        var labels = Labels ?? [];
        var every = (int)Math.Ceiling((double)count / MaxLabels);
        for (var index = count - 1; index >= 0; index -= every)
        {
            if (index >= labels.Count)
            {
                continue;
            }

            var text = CreateText(labels[index]);
            var x = Math.Clamp(HorizontalPosition(plot, index, count) - (text.Width / 2), 0, Math.Max(0, ActualWidth - text.Width));
            drawingContext.DrawText(text, new Point(x, plot.Bottom + 8));
        }
    }

    private static void DrawSeries(DrawingContext drawingContext, Rect plot, ChartSeries series, int count, double top)
    {
        var color = HexColors.ToColor(series.Color);
        var points = series.Values
            .Select((value, index) => new Point(HorizontalPosition(plot, index, count), plot.Bottom - (plot.Height * value / top)))
            .ToList();
        if (points.Count == 0)
        {
            return;
        }

        var line = new StreamGeometry();
        using (var context = line.Open())
        {
            context.BeginFigure(points[0], isFilled: false, isClosed: false);
            context.PolyLineTo([.. points.Skip(1)], isStroked: true, isSmoothJoin: true);
        }

        line.Freeze();

        var area = new StreamGeometry();
        using (var context = area.Open())
        {
            context.BeginFigure(new Point(points[0].X, plot.Bottom), isFilled: true, isClosed: true);
            context.PolyLineTo(points, isStroked: false, isSmoothJoin: false);
            context.LineTo(new Point(points[^1].X, plot.Bottom), isStroked: false, isSmoothJoin: false);
        }

        area.Freeze();

        var fill = new LinearGradientBrush(Color.FromArgb(46, color.R, color.G, color.B), Color.FromArgb(0, color.R, color.G, color.B), 90);
        fill.Freeze();
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        var pen = new Pen(brush, 3) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();

        drawingContext.DrawGeometry(fill, null, area);
        drawingContext.DrawGeometry(null, pen, line);

        if (points.Count <= MaxDots)
        {
            foreach (var point in points)
            {
                drawingContext.DrawEllipse(Brushes.White, pen, point, 4, 4);
            }
        }
    }

    private FormattedText CreateText(string text) => new(
        text,
        CultureInfo.CurrentCulture,
        FlowDirection.LeftToRight,
        LabelTypeface,
        FontSize,
        LabelBrush,
        VisualTreeHelper.GetDpi(this).PixelsPerDip);
}
