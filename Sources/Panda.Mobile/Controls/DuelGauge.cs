using Panda.Mobile.Converters;

namespace Panda.Mobile.Controls;

public sealed class DuelGauge : GraphicsView, IDrawable
{
    public static readonly BindableProperty ShareProperty = BindableProperty.Create(
        nameof(Share), typeof(double), typeof(DuelGauge), 0.5, propertyChanged: OnShareChanged);

    public static readonly BindableProperty LeftMainProperty = BindableProperty.Create(
        nameof(LeftMain), typeof(string), typeof(DuelGauge), string.Empty, propertyChanged: OnLookChanged);

    public static readonly BindableProperty LeftLightProperty = BindableProperty.Create(
        nameof(LeftLight), typeof(string), typeof(DuelGauge), string.Empty, propertyChanged: OnLookChanged);

    public static readonly BindableProperty RightMainProperty = BindableProperty.Create(
        nameof(RightMain), typeof(string), typeof(DuelGauge), string.Empty, propertyChanged: OnLookChanged);

    public static readonly BindableProperty RightLightProperty = BindableProperty.Create(
        nameof(RightLight), typeof(string), typeof(DuelGauge), string.Empty, propertyChanged: OnLookChanged);

    private const double Smallest = 0.06;
    private const string SlideName = "slide";

    private double _shown = 0.5;

    public DuelGauge()
    {
        Drawable = this;
        InputTransparent = true;
    }

    public double Share
    {
        get => (double)GetValue(ShareProperty);
        set => SetValue(ShareProperty, value);
    }

    public string LeftMain
    {
        get => (string)GetValue(LeftMainProperty);
        set => SetValue(LeftMainProperty, value);
    }

    public string LeftLight
    {
        get => (string)GetValue(LeftLightProperty);
        set => SetValue(LeftLightProperty, value);
    }

    public string RightMain
    {
        get => (string)GetValue(RightMainProperty);
        set => SetValue(RightMainProperty, value);
    }

    public string RightLight
    {
        get => (string)GetValue(RightLightProperty);
        set => SetValue(RightLightProperty, value);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        if (dirtyRect.Width <= 0 || dirtyRect.Height <= 0)
        {
            return;
        }

        var split = dirtyRect.X + (dirtyRect.Width * (float)Math.Clamp(_shown, Smallest, 1 - Smallest));
        var left = new RectF(dirtyRect.X, dirtyRect.Y, split - dirtyRect.X, dirtyRect.Height);
        var right = new RectF(split, dirtyRect.Y, dirtyRect.Right - split, dirtyRect.Height);
        var outline = new PathF();
        outline.AppendRoundedRectangle(dirtyRect, dirtyRect.Height / 2);

        canvas.SaveState();
        canvas.ClipPath(outline);
        Fill(canvas, left, LeftMain, Pick(LeftLight, LeftMain));
        Fill(canvas, right, Pick(RightLight, RightMain), RightMain);
        canvas.FillColor = Colors.White;
        canvas.FillRectangle(split - 1.5f, dirtyRect.Y, 3, dirtyRect.Height);
        canvas.RestoreState();
    }

    private static string Pick(string preferred, string fallback) => string.IsNullOrEmpty(preferred) ? fallback : preferred;

    private static void Fill(ICanvas canvas, RectF area, string from, string to)
    {
        if (area.Width <= 0)
        {
            return;
        }

        var paint = new LinearGradientPaint
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 0),
            StartColor = HexColors.ToColor(from),
            EndColor = HexColors.ToColor(to),
        };
        canvas.SaveState();
        canvas.SetFillPaint(paint, area);
        canvas.FillRectangle(area);
        canvas.RestoreState();
    }

    private static void OnLookChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((DuelGauge)bindable).Invalidate();

    private static void OnShareChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((DuelGauge)bindable).Slide();

    private void Slide()
    {
        this.AbortAnimation(SlideName);

        if (!Motion.IsEnabled || Handler is null)
        {
            _shown = Share;
            Invalidate();
            return;
        }

        var slide = new Animation(
            value =>
            {
                _shown = value;
                Invalidate();
            },
            _shown,
            Share,
            Easing.CubicOut);
        slide.Commit(this, SlideName, 16, 700);
    }
}
