namespace Panda.Mobile.Controls;

public enum BubbleKind
{
    Tile,
    Hero,
    Banner,
}

public sealed class BubbleLayer : GraphicsView, IDrawable
{
    public static readonly BindableProperty FillProperty = BindableProperty.Create(
        nameof(Fill), typeof(Brush), typeof(BubbleLayer), null, propertyChanged: OnLookChanged);

    public static readonly BindableProperty KindProperty = BindableProperty.Create(
        nameof(Kind), typeof(BubbleKind), typeof(BubbleLayer), BubbleKind.Tile, propertyChanged: OnLookChanged);

    public BubbleLayer()
    {
        Drawable = this;
        InputTransparent = true;
    }

    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public BubbleKind Kind
    {
        get => (BubbleKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        if (Fill is not SolidColorBrush { Color: { } color } || dirtyRect.Width <= 0 || dirtyRect.Height <= 0)
        {
            return;
        }

        var width = dirtyRect.Width;
        var height = dirtyRect.Height;
        canvas.SaveState();
        canvas.FillColor = color;

        if (Kind == BubbleKind.Hero)
        {
            FillCircle(canvas, width * 0.14f, height * 1.3f, height);
            FillCircle(canvas, width * 0.88f, height * -0.25f, height * 0.9f);
        }
        else if (Kind == BubbleKind.Banner)
        {
            FillCircle(canvas, width - (height * 0.35f), height * 0.05f, height * 0.95f);
        }
        else
        {
            canvas.FillEllipse((width * 0.92f) - (width * 0.46f), (height * 0.08f) - (height * 0.5f), width * 0.92f, height);
        }

        canvas.RestoreState();
    }

    private static void FillCircle(ICanvas canvas, float centerX, float centerY, float radius) =>
        canvas.FillEllipse(centerX - radius, centerY - radius, radius * 2, radius * 2);

    private static void OnLookChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((BubbleLayer)bindable).Invalidate();
}
