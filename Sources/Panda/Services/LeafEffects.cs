using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Panda.Services;

public static class LeafEffects
{
    private static readonly Geometry Leaf = CreateLeaf();

    private static readonly Color[] Greens =
    [
        Color.FromRgb(0x5F, 0xD0, 0x8C),
        Color.FromRgb(0x2F, 0xA8, 0x72),
        Color.FromRgb(0x8F, 0xE3, 0xB0),
        Color.FromRgb(0x1F, 0x82, 0x57),
    ];

    private static readonly Color[] Festive =
    [
        Color.FromRgb(0x5F, 0xD0, 0x8C),
        Color.FromRgb(0x2F, 0xA8, 0x72),
        Color.FromRgb(0xFF, 0xD0, 0x45),
        Color.FromRgb(0xFF, 0x8F, 0xA8),
        Color.FromRgb(0x5C, 0xC0, 0xFF),
    ];

    public static void Burst(Canvas canvas, Point origin, int count, Color accent)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        for (var index = 0; index < count; index++)
        {
            var color = index % 3 == 0 ? accent : Greens[Random.Shared.Next(Greens.Length)];
            var angle = Random.Shared.NextDouble() * Math.PI * 2;
            var distance = 50 + (Random.Shared.NextDouble() * 150);
            var rise = 30 + (Random.Shared.NextDouble() * 90);
            var fall = 70 + (Random.Shared.NextDouble() * 130);
            var duration = TimeSpan.FromSeconds(0.9 + (Random.Shared.NextDouble() * 0.7));

            Launch(
                canvas,
                color,
                origin,
                new Point(origin.X + (Math.Cos(angle) * distance), origin.Y + fall),
                origin.Y - rise,
                duration,
                TimeSpan.Zero);
        }
    }

    public static void Rain(Canvas canvas, int count)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        var width = canvas.ActualWidth;
        var height = canvas.ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        for (var index = 0; index < count; index++)
        {
            var start = new Point(Random.Shared.NextDouble() * width, -30);
            var end = new Point(start.X + ((Random.Shared.NextDouble() - 0.5) * 260), height + 40);

            Launch(
                canvas,
                Festive[Random.Shared.Next(Festive.Length)],
                start,
                end,
                start.Y,
                TimeSpan.FromSeconds(2.2 + (Random.Shared.NextDouble() * 2.2)),
                TimeSpan.FromSeconds(Random.Shared.NextDouble() * 1.6));
        }
    }

    public static void FlyText(Canvas canvas, string text, Brush brush, Point from, Point to)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        var duration = TimeSpan.FromSeconds(0.85);
        var translate = new TranslateTransform(from.X, from.Y);
        var scale = new ScaleTransform(1, 1);
        var label = new TextBlock
        {
            Text = text,
            FontSize = 26,
            FontWeight = FontWeights.Black,
            Foreground = brush,
            IsHitTestVisible = false,
            RenderTransform = new TransformGroup { Children = { scale, new TranslateTransform(-18, -18), translate } },
        };

        canvas.Children.Add(label);

        var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
        translate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(to.X, duration) { EasingFunction = ease });

        var vertical = new DoubleAnimationUsingKeyFrames { Duration = duration };
        vertical.KeyFrames.Add(new EasingDoubleKeyFrame(Math.Min(from.Y, to.Y) - 46, KeyTime.FromPercent(0.45), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        vertical.KeyFrames.Add(new EasingDoubleKeyFrame(to.Y, KeyTime.FromPercent(1), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        translate.BeginAnimation(TranslateTransform.YProperty, vertical);

        var grow = new DoubleAnimationUsingKeyFrames { Duration = duration };
        grow.KeyFrames.Add(new EasingDoubleKeyFrame(1.5, KeyTime.FromPercent(0.4), ease));
        grow.KeyFrames.Add(new EasingDoubleKeyFrame(0.9, KeyTime.FromPercent(1), ease));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);

        var fade = new DoubleAnimationUsingKeyFrames { Duration = duration };
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromPercent(0.75)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1)));
        fade.Completed += (_, _) => canvas.Children.Remove(label);
        label.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private static void Launch(Canvas canvas, Color color, Point start, Point end, double peak, TimeSpan duration, TimeSpan delay)
    {
        var size = 0.7 + (Random.Shared.NextDouble() * 0.8);
        var rotate = new RotateTransform(Random.Shared.NextDouble() * 360);
        var translate = new TranslateTransform(start.X, start.Y);
        var brush = new SolidColorBrush(color);
        brush.Freeze();

        var leaf = new Path
        {
            Data = Leaf,
            Fill = brush,
            IsHitTestVisible = false,
            Opacity = 0,
            RenderTransform = new TransformGroup { Children = { new ScaleTransform(size, size), rotate, translate } },
        };

        canvas.Children.Add(leaf);

        translate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(start.X, end.X, duration)
        {
            BeginTime = delay,
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
        });

        var vertical = new DoubleAnimationUsingKeyFrames { Duration = duration, BeginTime = delay };
        vertical.KeyFrames.Add(new EasingDoubleKeyFrame(peak, KeyTime.FromPercent(0.3), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        vertical.KeyFrames.Add(new EasingDoubleKeyFrame(end.Y, KeyTime.FromPercent(1), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        translate.BeginAnimation(TranslateTransform.YProperty, vertical);

        var turn = (Random.Shared.NextDouble() - 0.5) * 900;
        rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(rotate.Angle + turn, duration) { BeginTime = delay });

        var fade = new DoubleAnimationUsingKeyFrames { Duration = duration, BeginTime = delay };
        fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromPercent(0)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromPercent(0.7)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1)));
        fade.Completed += (_, _) => canvas.Children.Remove(leaf);
        leaf.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private static Geometry CreateLeaf()
    {
        var geometry = Geometry.Parse("M0,-12 C8,-8 10,3 0,12 C-10,3 -8,-8 0,-12 Z");
        geometry.Freeze();
        return geometry;
    }
}
