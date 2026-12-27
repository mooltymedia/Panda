using System.Globalization;
using Panda.Core.ViewModels;
using Panda.Mobile.Converters;

namespace Panda.Mobile.Controls;

public sealed class LineChart : GraphicsView, IDrawable
{
    public static readonly BindableProperty SeriesProperty = BindableProperty.Create(
        nameof(Series), typeof(IReadOnlyList<ChartSeries>), typeof(LineChart), null, propertyChanged: OnLookChanged);

    public static readonly BindableProperty LabelsProperty = BindableProperty.Create(
        nameof(Labels), typeof(IReadOnlyList<string>), typeof(LineChart), null, propertyChanged: OnLookChanged);

    public static readonly BindableProperty TextColorProperty = BindableProperty.Create(
        nameof(TextColor), typeof(Color), typeof(LineChart), Colors.Gray, propertyChanged: OnLookChanged);

    public static readonly BindableProperty GridColorProperty = BindableProperty.Create(
        nameof(GridColor), typeof(Color), typeof(LineChart), Colors.LightGray, propertyChanged: OnLookChanged);

    private const int GridLines = 4;
    private const int MaxLabels = 6;
    private const int MaxPointsWithDots = 16;
    private const float LeftMargin = 34;
    private const float RightMargin = 12;
    private const float TopMargin = 10;
    private const float BottomMargin = 24;
    private const float FontSize = 11;

    private static readonly double[] NiceSteps = [1, 2, 2.5, 5, 10];

    public LineChart()
    {
        Drawable = this;
        InputTransparent = true;
    }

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

    public Color TextColor
    {
        get => (Color)GetValue(TextColorProperty);
        set => SetValue(TextColorProperty, value);
    }

    public Color GridColor
    {
        get => (Color)GetValue(GridColorProperty);
        set => SetValue(GridColorProperty, value);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        var plot = new RectF(
            dirtyRect.X + LeftMargin,
            dirtyRect.Y + TopMargin,
            dirtyRect.Width - LeftMargin - RightMargin,
            dirtyRect.Height - TopMargin - BottomMargin);
        if (plot.Width <= 0 || plot.Height <= 0)
        {
            return;
        }

        var series = Series ?? [];
        var count = series.Count == 0 ? 0 : series.Max(one => one.Values.Count);
        var highest = series.SelectMany(one => one.Values).DefaultIfEmpty(0).Max();
        var step = FindStep(highest);
        var top = step * GridLines;

        DrawGrid(canvas, plot, step);
        DrawLabels(canvas, plot, count);

        foreach (var one in series)
        {
            DrawSeries(canvas, plot, one, count, top);
        }
    }

    private static double FindStep(double highest)
    {
        if (highest <= 0)
        {
            return 1;
        }

        var rough = highest / GridLines;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(rough)));
        foreach (var nice in NiceSteps)
        {
            if (nice * magnitude >= rough)
            {
                return Math.Max(1, nice * magnitude);
            }
        }

        return Math.Max(1, 10 * magnitude);
    }

    private static float Across(RectF plot, int index, int count) =>
        count <= 1 ? plot.Center.X : plot.X + (plot.Width * index / (count - 1));

    private static void OnLookChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((LineChart)bindable).Invalidate();

    private static void DrawSeries(ICanvas canvas, RectF plot, ChartSeries series, int count, double top)
    {
        if (series.Values.Count == 0)
        {
            return;
        }

        var color = HexColors.ToColor(series.Color);
        var points = new PointF[series.Values.Count];
        for (var index = 0; index < points.Length; index++)
        {
            points[index] = new PointF(
                Across(plot, index, count),
                plot.Bottom - (float)(plot.Height * Math.Clamp(series.Values[index] / top, 0, 1)));
        }

        var line = new PathF();
        line.MoveTo(points[0]);
        for (var index = 1; index < points.Length; index++)
        {
            line.LineTo(points[index]);
        }

        if (points.Length > 1)
        {
            var area = new PathF(line);
            area.LineTo(points[^1].X, plot.Bottom);
            area.LineTo(points[0].X, plot.Bottom);
            area.Close();

            var paint = new LinearGradientPaint
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                StartColor = color.WithAlpha(0.18f),
                EndColor = color.WithAlpha(0),
            };
            canvas.SaveState();
            canvas.SetFillPaint(paint, plot);
            canvas.FillPath(area);
            canvas.RestoreState();

            canvas.StrokeColor = color;
            canvas.StrokeSize = 3;
            canvas.StrokeLineCap = LineCap.Round;
            canvas.StrokeLineJoin = LineJoin.Round;
            canvas.DrawPath(line);
        }

        if (points.Length <= MaxPointsWithDots)
        {
            canvas.FillColor = color;
            foreach (var point in points)
            {
                canvas.FillCircle(point, 4);
            }
        }
    }

    private void DrawGrid(ICanvas canvas, RectF plot, double step)
    {
        canvas.StrokeColor = GridColor;
        canvas.StrokeSize = 1;
        canvas.FontColor = TextColor;
        canvas.FontSize = FontSize;

        for (var line = 0; line <= GridLines; line++)
        {
            var y = plot.Bottom - (plot.Height * line / GridLines);
            canvas.DrawLine(plot.X, y, plot.Right, y);
            canvas.DrawString(
                (step * line).ToString("0.#", CultureInfo.CurrentCulture),
                plot.X - LeftMargin,
                y - 9,
                LeftMargin - 8,
                18,
                HorizontalAlignment.Right,
                VerticalAlignment.Center);
        }
    }

    private void DrawLabels(ICanvas canvas, RectF plot, int count)
    {
        var labels = Labels ?? [];
        if (labels.Count == 0 || count == 0)
        {
            return;
        }

        var stride = Math.Max(1, (int)Math.Ceiling(count / (double)MaxLabels));
        var last = Math.Min(count, labels.Count) - 1;
        canvas.FontColor = TextColor;
        canvas.FontSize = FontSize;

        for (var index = last; index >= 0; index -= stride)
        {
            var x = Across(plot, index, count);
            var alignment = index == last && count > 1 ? HorizontalAlignment.Right : HorizontalAlignment.Center;
            var left = alignment == HorizontalAlignment.Right ? x - 52 + RightMargin : x - 30;
            canvas.DrawString(labels[index], left, plot.Bottom + 5, alignment == HorizontalAlignment.Right ? 52 : 60, 18, alignment, VerticalAlignment.Center);
        }
    }
}
