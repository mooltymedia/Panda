using System.Windows;
using System.Windows.Media;
using Panda.Core.Localization;

namespace Panda.Controls;

public sealed class FlagView : FrameworkElement
{
    public static readonly DependencyProperty LanguageCodeProperty = DependencyProperty.Register(
        nameof(LanguageCode), typeof(string), typeof(FlagView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double Corner = 4;

    private static readonly Pen Outline = CreateOutline();

    public string? LanguageCode
    {
        get => (string?)GetValue(LanguageCodeProperty);
        set => SetValue(LanguageCodeProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);

        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 1 || height <= 1)
        {
            return;
        }

        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, width, height), Corner, Corner));
        switch (LanguageCode)
        {
            case AppLanguages.French:
                DrawColumns(drawingContext, width, height, 0x1F3F94, 0xFFFFFF, 0xE1000F);
                break;
            case AppLanguages.Italian:
                DrawColumns(drawingContext, width, height, 0x008C45, 0xFFFFFF, 0xCD212A);
                break;
            case AppLanguages.German:
                Fill(drawingContext, 0x1E1E1E, 0, 0, width, height);
                Fill(drawingContext, 0xDD0000, 0, height / 3, width, height * 2 / 3);
                Fill(drawingContext, 0xFFCE00, 0, height * 2 / 3, width, height / 3);
                break;
            case AppLanguages.Spanish:
                Fill(drawingContext, 0xC60B1E, 0, 0, width, height);
                Fill(drawingContext, 0xFFC400, 0, height / 4, width, height / 2);
                break;
            case AppLanguages.Portuguese:
                DrawBrazil(drawingContext, width, height);
                break;
            default:
                DrawUnitedKingdom(drawingContext, width, height);
                break;
        }

        drawingContext.Pop();
        drawingContext.DrawRoundedRectangle(null, Outline, new Rect(0.5, 0.5, width - 1, height - 1), Corner, Corner);
    }

    private static void DrawColumns(DrawingContext context, double width, double height, int left, int middle, int right)
    {
        Fill(context, middle, 0, 0, width, height);
        Fill(context, left, 0, 0, width / 3, height);
        Fill(context, right, width * 2 / 3, 0, width / 3, height);
    }

    private static void DrawBrazil(DrawingContext context, double width, double height)
    {
        Fill(context, 0x009B3A, 0, 0, width, height);
        var diamond = new StreamGeometry();
        using (var path = diamond.Open())
        {
            path.BeginFigure(new Point(width * 0.1, height / 2), true, true);
            path.LineTo(new Point(width / 2, height * 0.12), false, false);
            path.LineTo(new Point(width * 0.9, height / 2), false, false);
            path.LineTo(new Point(width / 2, height * 0.88), false, false);
        }

        diamond.Freeze();
        context.DrawGeometry(CreateBrush(0xFEDF00), null, diamond);
        context.DrawEllipse(CreateBrush(0x002776), null, new Point(width / 2, height / 2), height * 0.22, height * 0.22);
    }

    private static void DrawUnitedKingdom(DrawingContext context, double width, double height)
    {
        Fill(context, 0x012169, 0, 0, width, height);
        DrawDiagonals(context, 0xFFFFFF, height * 0.2, width, height);
        DrawDiagonals(context, 0xC8102E, height * 0.08, width, height);
        DrawCross(context, 0xFFFFFF, height * 0.34, width, height);
        DrawCross(context, 0xC8102E, height * 0.2, width, height);
    }

    private static void DrawDiagonals(DrawingContext context, int color, double size, double width, double height)
    {
        var pen = new Pen(CreateBrush(color), size);
        pen.Freeze();
        context.DrawLine(pen, new Point(0, 0), new Point(width, height));
        context.DrawLine(pen, new Point(0, height), new Point(width, 0));
    }

    private static void DrawCross(DrawingContext context, int color, double size, double width, double height)
    {
        Fill(context, color, (width - size) / 2, 0, size, height);
        Fill(context, color, 0, (height - size) / 2, width, size);
    }

    private static void Fill(DrawingContext context, int color, double x, double y, double width, double height) =>
        context.DrawRectangle(CreateBrush(color), null, new Rect(x, y, width, height));

    private static SolidColorBrush CreateBrush(int color)
    {
        var brush = new SolidColorBrush(Color.FromRgb((byte)(color >> 16), (byte)(color >> 8), (byte)color));
        brush.Freeze();
        return brush;
    }

    private static Pen CreateOutline()
    {
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(0x24, 0, 0, 0)), 1);
        pen.Freeze();
        return pen;
    }
}
