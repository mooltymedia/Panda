namespace Panda.Mobile.Controls;

public sealed class Glyph : GraphicsView, IDrawable
{
    public static readonly BindableProperty KindProperty = BindableProperty.Create(
        nameof(Kind), typeof(string), typeof(Glyph), string.Empty, propertyChanged: OnLookChanged);

    public static readonly BindableProperty StrokeProperty = BindableProperty.Create(
        nameof(Stroke), typeof(Color), typeof(Glyph), Colors.White, propertyChanged: OnLookChanged);

    public static readonly BindableProperty ThicknessProperty = BindableProperty.Create(
        nameof(Thickness), typeof(double), typeof(Glyph), 2.0, propertyChanged: OnLookChanged);

    public Glyph()
    {
        Drawable = this;
        InputTransparent = true;
    }

    public string Kind
    {
        get => (string)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public Color Stroke
    {
        get => (Color)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public double Thickness
    {
        get => (double)GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        var path = IconPaths.Find(Kind);
        var side = Math.Min(dirtyRect.Width, dirtyRect.Height);
        if (path is null || side <= 0 || Stroke is null)
        {
            return;
        }

        var scale = side / IconPaths.Size;
        canvas.SaveState();
        canvas.Translate(dirtyRect.X + ((dirtyRect.Width - side) / 2), dirtyRect.Y + ((dirtyRect.Height - side) / 2));
        canvas.Scale(scale, scale);
        canvas.StrokeColor = Stroke;
        canvas.StrokeSize = (float)Thickness;
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeLineJoin = LineJoin.Round;
        canvas.DrawPath(path);
        canvas.RestoreState();
    }

    private static void OnLookChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((Glyph)bindable).Invalidate();
}
