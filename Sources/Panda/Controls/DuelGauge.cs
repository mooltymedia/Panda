using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Panda.Converters;

namespace Panda.Controls;

public sealed class DuelGauge : FrameworkElement
{
    public static readonly DependencyProperty ShareProperty = DependencyProperty.Register(
        nameof(Share), typeof(double), typeof(DuelGauge), new PropertyMetadata(0.5, OnShareChanged));

    public static readonly DependencyProperty LeftMainProperty = RegisterColor(nameof(LeftMain));

    public static readonly DependencyProperty LeftLightProperty = RegisterColor(nameof(LeftLight));

    public static readonly DependencyProperty RightMainProperty = RegisterColor(nameof(RightMain));

    public static readonly DependencyProperty RightLightProperty = RegisterColor(nameof(RightLight));

    public static readonly DependencyProperty ShowMarkProperty = DependencyProperty.Register(
        nameof(ShowMark), typeof(bool), typeof(DuelGauge), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsAnimatedProperty = DependencyProperty.Register(
        nameof(IsAnimated), typeof(bool), typeof(DuelGauge), new PropertyMetadata(false, OnAnimatedChanged));

    private static readonly DependencyProperty DisplayShareProperty = DependencyProperty.Register(
        "DisplayShare", typeof(double), typeof(DuelGauge), new FrameworkPropertyMetadata(0.5, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly DependencyProperty ShineProperty = DependencyProperty.Register(
        "Shine", typeof(double), typeof(DuelGauge), new FrameworkPropertyMetadata(-1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double ShineWidth = 0.22;

    private static readonly Brush MarkBrush = CreateFrozen(Color.FromArgb(90, 20, 40, 30));
    private static readonly TimeSpan MoveDuration = TimeSpan.FromSeconds(0.7);
    private static readonly TimeSpan ShineDuration = TimeSpan.FromSeconds(3.2);

    public DuelGauge()
    {
        Loaded += (_, _) =>
        {
            SetDisplayShare(Share, animate: false);
            UpdateShine();
        };
        Unloaded += (_, _) => BeginAnimation(ShineProperty, null);
    }

    public double Share
    {
        get => (double)GetValue(ShareProperty);
        set => SetValue(ShareProperty, value);
    }

    public string? LeftMain
    {
        get => (string?)GetValue(LeftMainProperty);
        set => SetValue(LeftMainProperty, value);
    }

    public string? LeftLight
    {
        get => (string?)GetValue(LeftLightProperty);
        set => SetValue(LeftLightProperty, value);
    }

    public string? RightMain
    {
        get => (string?)GetValue(RightMainProperty);
        set => SetValue(RightMainProperty, value);
    }

    public string? RightLight
    {
        get => (string?)GetValue(RightLightProperty);
        set => SetValue(RightLightProperty, value);
    }

    public bool ShowMark
    {
        get => (bool)GetValue(ShowMarkProperty);
        set => SetValue(ShowMarkProperty, value);
    }

    public bool IsAnimated
    {
        get => (bool)GetValue(IsAnimatedProperty);
        set => SetValue(IsAnimatedProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);

        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var radius = height / 2;
        var split = width * Math.Clamp((double)GetValue(DisplayShareProperty), 0, 1);

        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, width, height), radius, radius));
        drawingContext.DrawRectangle(CreateFill(LeftMain, LeftLight ?? LeftMain), null, new Rect(0, 0, split, height));
        drawingContext.DrawRectangle(CreateFill(RightLight ?? RightMain, RightMain), null, new Rect(split, 0, width - split, height));

        var shine = (double)GetValue(ShineProperty);
        if (shine > -ShineWidth && shine < 1)
        {
            var band = new LinearGradientBrush(
                [new GradientStop(Colors.Transparent, 0), new GradientStop(Color.FromArgb(110, 255, 255, 255), 0.5), new GradientStop(Colors.Transparent, 1)],
                new Point(0, 0),
                new Point(1, 0));
            drawingContext.DrawRectangle(band, null, new Rect(shine * width, 0, ShineWidth * width, height));
        }

        if (ShowMark)
        {
            drawingContext.DrawRectangle(MarkBrush, null, new Rect(Math.Round(width / 2) - 1, 0, 2, height));
        }

        drawingContext.Pop();
    }

    private static DependencyProperty RegisterColor(string name) => DependencyProperty.Register(
        name, typeof(string), typeof(DuelGauge), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private static SolidColorBrush CreateFrozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush CreateFill(string? from, string? to)
    {
        var brush = new LinearGradientBrush(HexColors.ToColor(from), HexColors.ToColor(to), new Point(0, 0), new Point(1, 0));
        brush.Freeze();
        return brush;
    }

    private static void OnShareChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var gauge = (DuelGauge)sender;
        gauge.SetDisplayShare((double)e.NewValue, gauge.IsAnimated && gauge.IsLoaded);
    }

    private static void OnAnimatedChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((DuelGauge)sender).UpdateShine();

    private void SetDisplayShare(double share, bool animate)
    {
        if (!animate)
        {
            BeginAnimation(DisplayShareProperty, null);
            SetValue(DisplayShareProperty, share);
            return;
        }

        BeginAnimation(DisplayShareProperty, new DoubleAnimation(share, MoveDuration)
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.5 },
        });
    }

    private void UpdateShine()
    {
        if (!IsAnimated || !IsLoaded)
        {
            BeginAnimation(ShineProperty, null);
            return;
        }

        BeginAnimation(ShineProperty, new DoubleAnimation(-ShineWidth, 2.4, ShineDuration) { RepeatBehavior = RepeatBehavior.Forever });
    }
}
