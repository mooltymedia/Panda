using System.Diagnostics;
using Font = Microsoft.Maui.Graphics.Font;

namespace Panda.Mobile.Controls;

public sealed class LeafLayer : GraphicsView, IDrawable
{
    private const double RiseShare = 0.3;
    private const double FadeFrom = 0.7;
    private const double TextLength = 0.85;
    private const float TextSize = 26;

    private static readonly PathF LeafShape = PathBuilder.Build("M0,-12 C8,-8 10,3 0,12 C-10,3 -8,-8 0,-12 Z");

    private static readonly Color[] Greens =
    [
        Color.FromArgb("#5FD08C"),
        Color.FromArgb("#2FA872"),
        Color.FromArgb("#8FE3B0"),
        Color.FromArgb("#1F8257"),
    ];

    private static readonly Color[] Festive =
    [
        Color.FromArgb("#5FD08C"),
        Color.FromArgb("#2FA872"),
        Color.FromArgb("#FFD045"),
        Color.FromArgb("#FF8FA8"),
        Color.FromArgb("#5CC0FF"),
    ];

    private readonly List<Leaf> _leaves = [];
    private readonly List<FlyingText> _texts = [];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private IDispatcherTimer? _timer;

    public LeafLayer()
    {
        Drawable = this;
        InputTransparent = true;
    }

    public static Color Gold { get; } = Color.FromArgb("#FFD045");

    public void Burst(Point origin, int count, Color accent)
    {
        for (var index = 0; index < count; index++)
        {
            var angle = Random.Shared.NextDouble() * Math.PI * 2;
            var distance = 40 + (Random.Shared.NextDouble() * 120);
            var rise = 30 + (Random.Shared.NextDouble() * 90);
            var fall = 70 + (Random.Shared.NextDouble() * 130);

            Launch(
                index % 3 == 0 ? accent : Greens[Random.Shared.Next(Greens.Length)],
                origin,
                new Point(origin.X + (Math.Cos(angle) * distance), origin.Y + fall),
                origin.Y - rise,
                0.9 + (Random.Shared.NextDouble() * 0.7),
                0);
        }

        Run();
    }

    public void Rain(int count)
    {
        if (Width <= 0 || Height <= 0)
        {
            return;
        }

        for (var index = 0; index < count; index++)
        {
            var start = new Point(Random.Shared.NextDouble() * Width, -30);
            var end = new Point(start.X + ((Random.Shared.NextDouble() - 0.5) * 220), Height + 40);

            Launch(
                Festive[Random.Shared.Next(Festive.Length)],
                start,
                end,
                start.Y,
                2.2 + (Random.Shared.NextDouble() * 2.2),
                Random.Shared.NextDouble() * 1.6);
        }

        Run();
    }

    public void FlyText(string text, Color color, Point from, Point to)
    {
        _texts.Add(new FlyingText(text, color, from, to, _clock.Elapsed.TotalSeconds));
        Run();
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        var now = _clock.Elapsed.TotalSeconds;
        foreach (var leaf in _leaves)
        {
            DrawLeaf(canvas, leaf, (now - leaf.StartedAt) / leaf.Duration);
        }

        foreach (var text in _texts)
        {
            DrawText(canvas, text, (now - text.StartedAt) / TextLength);
        }
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();

        if (Handler is null)
        {
            _timer?.Stop();
            _leaves.Clear();
            _texts.Clear();
        }
    }

    private static double Blend(double from, double to, double share) => from + ((to - from) * share);

    private static double EaseOut(double share) => 1 - ((1 - share) * (1 - share));

    private static double EaseIn(double share) => share * share;

    private static double Arc(double from, double peak, double to, double progress) =>
        progress < RiseShare
            ? Blend(from, peak, EaseOut(progress / RiseShare))
            : Blend(peak, to, EaseIn((progress - RiseShare) / (1 - RiseShare)));

    private static float Fade(double progress, double from) =>
        progress < from ? 1 : (float)Math.Max(0, 1 - ((progress - from) / (1 - from)));

    private static void DrawLeaf(ICanvas canvas, Leaf leaf, double progress)
    {
        if (progress is < 0 or >= 1)
        {
            return;
        }

        canvas.SaveState();
        canvas.Translate(
            (float)Blend(leaf.Start.X, leaf.End.X, EaseOut(progress)),
            (float)Arc(leaf.Start.Y, leaf.Peak, leaf.End.Y, progress));
        canvas.Rotate((float)(leaf.Angle + (leaf.Turn * progress)));
        canvas.Scale(leaf.Size, leaf.Size);
        canvas.FillColor = leaf.Color.WithAlpha(Fade(progress, FadeFrom));
        canvas.FillPath(LeafShape);
        canvas.RestoreState();
    }

    private static void DrawText(ICanvas canvas, FlyingText text, double progress)
    {
        if (progress is < 0 or >= 1)
        {
            return;
        }

        var growth = progress < 0.4 ? Blend(1, 1.5, progress / 0.4) : Blend(1.5, 0.9, (progress - 0.4) / 0.6);
        var peak = Math.Min(text.From.Y, text.To.Y) - 46;
        var x = Blend(text.From.X, text.To.X, progress * progress * (3 - (2 * progress)));
        var y = progress < 0.45
            ? Blend(text.From.Y, peak, EaseOut(progress / 0.45))
            : Blend(peak, text.To.Y, EaseIn((progress - 0.45) / 0.55));

        canvas.Font = Font.DefaultBold;
        canvas.FontSize = (float)(TextSize * growth);
        canvas.FontColor = text.Color.WithAlpha(Fade(progress, 0.75));
        canvas.DrawString(text.Text, (float)x - 60, (float)y - 24, 120, 48, HorizontalAlignment.Center, VerticalAlignment.Center);
    }

    private void Launch(Color color, Point start, Point end, double peak, double duration, double delay) =>
        _leaves.Add(new Leaf(
            color,
            start,
            end,
            peak,
            duration,
            _clock.Elapsed.TotalSeconds + delay,
            (float)(0.7 + (Random.Shared.NextDouble() * 0.8)),
            Random.Shared.NextDouble() * 360,
            (Random.Shared.NextDouble() - 0.5) * 900));

    private void Run()
    {
        if (Handler is null)
        {
            return;
        }

        if (_timer is null)
        {
            _timer = Dispatcher.CreateTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(16);
            _timer.Tick += OnTick;
        }

        if (!_timer.IsRunning)
        {
            _timer.Start();
        }
    }

    private void OnTick(object? sender, EventArgs e)
    {
        var now = _clock.Elapsed.TotalSeconds;
        _leaves.RemoveAll(leaf => now - leaf.StartedAt >= leaf.Duration);
        _texts.RemoveAll(text => now - text.StartedAt >= TextLength);

        if (_leaves.Count == 0 && _texts.Count == 0)
        {
            _timer?.Stop();
        }

        Invalidate();
    }

    private sealed record Leaf(Color Color, Point Start, Point End, double Peak, double Duration, double StartedAt, float Size, double Angle, double Turn);

    private sealed record FlyingText(string Text, Color Color, Point From, Point To, double StartedAt);
}
