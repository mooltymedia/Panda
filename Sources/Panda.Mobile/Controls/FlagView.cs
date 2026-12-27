using Panda.Core.Localization;

namespace Panda.Mobile.Controls;

public sealed class FlagView : GraphicsView, IDrawable
{
    private const float Corner = 4;

    private readonly string _language;

    public FlagView(string language)
    {
        _language = language;
        WidthRequest = 30;
        HeightRequest = 20;
        BackgroundColor = Colors.Transparent;
        InputTransparent = true;
        VerticalOptions = LayoutOptions.Center;
        Drawable = this;
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        var width = (float)Width;
        var height = (float)Height;
        var shape = new PathF();
        shape.AppendRoundedRectangle(0, 0, width, height, Corner);

        canvas.SaveState();
        canvas.ClipPath(shape);
        switch (_language)
        {
            case AppLanguages.French:
                DrawColumns(canvas, width, height, "#1F3F94", "#FFFFFF", "#E1000F");
                break;
            case AppLanguages.Italian:
                DrawColumns(canvas, width, height, "#008C45", "#FFFFFF", "#CD212A");
                break;
            case AppLanguages.German:
                Fill(canvas, "#1E1E1E", 0, 0, width, height / 3);
                Fill(canvas, "#DD0000", 0, height / 3, width, height / 3);
                Fill(canvas, "#FFCE00", 0, height * 2 / 3, width, height / 3);
                break;
            case AppLanguages.Spanish:
                Fill(canvas, "#C60B1E", 0, 0, width, height);
                Fill(canvas, "#FFC400", 0, height / 4, width, height / 2);
                break;
            case AppLanguages.Portuguese:
                DrawBrazil(canvas, width, height);
                break;
            default:
                DrawUnitedKingdom(canvas, width, height);
                break;
        }

        canvas.RestoreState();
        canvas.StrokeColor = Colors.Black.WithAlpha(0.14f);
        canvas.StrokeSize = 1;
        canvas.DrawRoundedRectangle(0.5f, 0.5f, width - 1, height - 1, Corner);
    }

    private static void DrawColumns(ICanvas canvas, float width, float height, string left, string middle, string right)
    {
        Fill(canvas, left, 0, 0, width / 3, height);
        Fill(canvas, middle, width / 3, 0, width / 3, height);
        Fill(canvas, right, width * 2 / 3, 0, width / 3, height);
    }

    private static void DrawBrazil(ICanvas canvas, float width, float height)
    {
        Fill(canvas, "#009B3A", 0, 0, width, height);
        var diamond = new PathF();
        diamond.MoveTo(width * 0.1f, height / 2);
        diamond.LineTo(width / 2, height * 0.12f);
        diamond.LineTo(width * 0.9f, height / 2);
        diamond.LineTo(width / 2, height * 0.88f);
        diamond.Close();
        canvas.FillColor = Color.FromArgb("#FEDF00");
        canvas.FillPath(diamond);
        canvas.FillColor = Color.FromArgb("#002776");
        canvas.FillCircle(width / 2, height / 2, height * 0.22f);
    }

    private static void DrawUnitedKingdom(ICanvas canvas, float width, float height)
    {
        Fill(canvas, "#012169", 0, 0, width, height);
        DrawDiagonals(canvas, "#FFFFFF", height * 0.2f, width, height);
        DrawDiagonals(canvas, "#C8102E", height * 0.08f, width, height);
        DrawCross(canvas, "#FFFFFF", height * 0.34f, width, height);
        DrawCross(canvas, "#C8102E", height * 0.2f, width, height);
    }

    private static void DrawDiagonals(ICanvas canvas, string color, float size, float width, float height)
    {
        canvas.StrokeColor = Color.FromArgb(color);
        canvas.StrokeSize = size;
        canvas.DrawLine(0, 0, width, height);
        canvas.DrawLine(0, height, width, 0);
    }

    private static void DrawCross(ICanvas canvas, string color, float size, float width, float height)
    {
        Fill(canvas, color, (width - size) / 2, 0, size, height);
        Fill(canvas, color, 0, (height - size) / 2, width, size);
    }

    private static void Fill(ICanvas canvas, string color, float x, float y, float width, float height)
    {
        canvas.FillColor = Color.FromArgb(color);
        canvas.FillRectangle(x, y, width, height);
    }
}
