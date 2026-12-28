using Panda.Core.Household;
using Panda.Core.ViewModels;
using Panda.Mobile.Converters;

namespace Panda.Mobile.Controls;

public sealed class PandaAvatar : GraphicsView, IDrawable
{
    public static readonly BindableProperty MainProperty = BindableProperty.Create(
        nameof(Main), typeof(string), typeof(PandaAvatar), MemberColors.All[0].Main, propertyChanged: OnLookChanged);

    public static readonly BindableProperty LightProperty = BindableProperty.Create(
        nameof(Light), typeof(string), typeof(PandaAvatar), MemberColors.All[0].Light, propertyChanged: OnLookChanged);

    public static readonly BindableProperty DarkProperty = BindableProperty.Create(
        nameof(Dark), typeof(string), typeof(PandaAvatar), MemberColors.All[0].Dark, propertyChanged: OnLookChanged);

    public static readonly BindableProperty MoodProperty = BindableProperty.Create(
        nameof(Mood), typeof(PandaMood), typeof(PandaAvatar), PandaMood.Happy, propertyChanged: OnLookChanged);

    public static readonly BindableProperty IsActiveProperty = BindableProperty.Create(
        nameof(IsActive), typeof(bool), typeof(PandaAvatar), false, propertyChanged: OnLookChanged);

    public static readonly BindableProperty ShowCrownProperty = BindableProperty.Create(
        nameof(ShowCrown), typeof(bool), typeof(PandaAvatar), false, propertyChanged: OnLookChanged);


    private const float Stage = 190;
    private const float DiscLeft = 20;
    private const float DiscTop = 34;
    private const float DiscSize = 150;
    private const float FigureScale = 0.3125f;
    private const float CrownScale = 1.4545f;
    private const double BreathDepth = -4;
    private const double CrownDepth = -5;
    private const int BreathCycles = 2;
    private const int CrownCycles = 3;
    private const uint IdleLength = 7200;
    private const uint IdleRate = 40;
    private const string IdleName = "idle";
    private const string JumpName = "jump";

    private static readonly Color Ink = Color.FromArgb("#23232B");
    private static readonly Color Belly = Color.FromArgb("#F4F6F8");
    private static readonly Color EarInside = Color.FromArgb("#3D3D4A");
    private static readonly Color Cheek = Color.FromArgb("#E6FFAFC0");
    private static readonly Color Tongue = Color.FromArgb("#FF8FA8");
    private static readonly Color Sweat = Color.FromArgb("#8FD3FF");
    private static readonly Color CrownEdge = Color.FromArgb("#E79B2C");
    private static readonly Color CrownJewel = Color.FromArgb("#FFE27A");
    private static readonly Color CrownShadow = Color.FromArgb("#66BE7800");
    private static readonly Color DiscShadow = Color.FromArgb("#2E000000");

    private static readonly PathF DiscClip = CreateDiscClip();
    private static readonly PathF Scarf = PathBuilder.Build("M96,366 C62,382 78,484 226,484 C374,484 390,382 356,366 Z");
    private static readonly PathF ScarfFolds = PathBuilder.Build("M96,414 C122,446 168,464 216,465 M340,436 C350,428 358,418 362,408");
    private static readonly PathF BackTail = PathBuilder.Build("M300,456 L332,452 L356,496 L326,510 Z");
    private static readonly PathF FrontTail = PathBuilder.Build("M276,456 L318,456 L312,520 L264,516 Z");
    private static readonly PathF Fringe = PathBuilder.Build("M268,498 L312,501 M276,503 L274,520 M289,504 L288,521 M302,505 L302,522");
    private static readonly PathF Knot = PathBuilder.Build("M276,430 C290,420 318,418 330,426 C342,436 340,460 330,468 C316,476 288,474 278,466 C268,456 268,440 276,430 Z");
    private static readonly PathF HappyEyeLeft = PathBuilder.Build("M152,286 Q171,260 190,286");
    private static readonly PathF HappyEyeRight = PathBuilder.Build("M262,286 Q281,260 300,286");
    private static readonly PathF NoseLine = PathBuilder.Build("M226,338 V348");
    private static readonly PathF Smile = PathBuilder.Build("M194,348 Q226,398 258,348 Q226,360 194,348 Z");
    private static readonly PathF EffortMouth = PathBuilder.Build("M206,350 Q226,364 246,350");
    private static readonly PathF SweatDrop = PathBuilder.Build("M362,184 c10,16 16,24 16,33 a16,16 0 0 1 -32,0 c0,-9 6,-17 16,-33 z");
    private static readonly PathF SweatShine = PathBuilder.Build("M356,214 a8,8 0 0 0 6,10");
    private static readonly PathF CrownShape = PathBuilder.Build("M3,26 L6,7 l9,9 l7,-14 l7,14 l9,-9 l3,19 z");

    private static readonly RadialGradientPaint HeadPaint = new()
    {
        Center = new Point(0.42, 0.32),
        Radius = 0.8,
        GradientStops =
        [
            new PaintGradientStop(0, Colors.White),
            new PaintGradientStop(0.55f, Colors.White),
            new PaintGradientStop(1, Color.FromArgb("#E3E9EE")),
        ],
    };

    private static readonly LinearGradientPaint CrownPaint = new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(0, 1),
        StartColor = CrownJewel,
        EndColor = Color.FromArgb("#FFB52E"),
    };

    private double _breath;
    private double _crown;

    public PandaAvatar()
    {
        Drawable = this;
        InputTransparent = true;
    }

    public string Main
    {
        get => (string)GetValue(MainProperty);
        set => SetValue(MainProperty, value);
    }

    public string Light
    {
        get => (string)GetValue(LightProperty);
        set => SetValue(LightProperty, value);
    }

    public string Dark
    {
        get => (string)GetValue(DarkProperty);
        set => SetValue(DarkProperty, value);
    }

    public PandaMood Mood
    {
        get => (PandaMood)GetValue(MoodProperty);
        set => SetValue(MoodProperty, value);
    }

    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    public bool ShowCrown
    {
        get => (bool)GetValue(ShowCrownProperty);
        set => SetValue(ShowCrownProperty, value);
    }


    public void Jump()
    {
        if (!Motion.IsEnabled || Handler is null)
        {
            return;
        }

        this.AbortAnimation(JumpName);

        var jump = new Animation
        {
            { 0, 0.3, new Animation(value => TranslationY = value, 0, -14, Easing.CubicOut) },
            { 0.3, 0.6, new Animation(value => TranslationY = value, -14, 0, Easing.CubicIn) },
            { 0, 0.3, new Animation(value => Scale = value, 1, 1.06) },
            { 0.3, 0.6, new Animation(value => Scale = value, 1.06, 0.97) },
            { 0.6, 1, new Animation(value => Scale = value, 0.97, 1, Easing.SpringOut) },
        };
        jump.Commit(this, JumpName, 16, 600, Easing.Linear, (_, _) =>
        {
            TranslationY = 0;
            Scale = 1;
        });
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        var side = Math.Min(dirtyRect.Width, dirtyRect.Height);
        if (side <= 0)
        {
            return;
        }

        var main = HexColors.ToColor(Main);
        var dark = HexColors.ToColor(Dark);
        var scale = side / Stage;

        canvas.SaveState();
        canvas.Translate(dirtyRect.X + ((dirtyRect.Width - side) / 2), dirtyRect.Y + ((dirtyRect.Height - side) / 2));
        canvas.Scale(scale, scale);
        canvas.Translate(DiscLeft, DiscTop);

        if (IsActive)
        {
            canvas.StrokeColor = main;
            canvas.StrokeSize = 4;
            canvas.DrawEllipse(-6, -6, DiscSize + 12, DiscSize + 12);
        }

        DrawDisc(canvas, HexColors.ToColor(Light));
        DrawFigure(canvas, main, dark);

        canvas.StrokeColor = main;
        canvas.StrokeSize = 5;
        canvas.DrawEllipse(2.5f, 2.5f, DiscSize - 5, DiscSize - 5);

        if (ShowCrown)
        {
            DrawCrown(canvas);
        }

        canvas.RestoreState();
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();

        Motion.Changed -= OnMotionChanged;
        if (Handler is not null)
        {
            Motion.Changed += OnMotionChanged;
        }

        UpdateIdleAnimation();
    }

    private static PathF CreateDiscClip()
    {
        var path = new PathF();
        path.AppendCircle(DiscSize / 2, DiscSize / 2, DiscSize / 2);
        return path;
    }

    private static void OnLookChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((PandaAvatar)bindable).Invalidate();

    private void OnMotionChanged(object? sender, EventArgs e) => UpdateIdleAnimation();

    private static double Wave(double progress, int cycles, double depth) =>
        depth * (1 - Math.Cos(2 * Math.PI * cycles * progress)) / 2;

    private static void DrawDisc(ICanvas canvas, Color light)
    {
        var disc = new RectF(0, 0, DiscSize, DiscSize);
        var paint = new LinearGradientPaint
        {
            StartPoint = new Point(0.2, 0),
            EndPoint = new Point(0.8, 1),
            StartColor = Colors.White,
            EndColor = light,
        };

        canvas.SaveState();
        canvas.SetShadow(new SizeF(0, 5), 9, DiscShadow);
        canvas.SetFillPaint(paint, disc);
        canvas.FillEllipse(disc);
        canvas.RestoreState();
    }

    private static void DrawEyePatch(ICanvas canvas, float centerX, float angle)
    {
        canvas.SaveState();
        canvas.Rotate(angle, centerX, 282);
        canvas.FillEllipse(centerX - 44, 226, 88, 112);
        canvas.RestoreState();
    }

    private static void DrawRoundStroke(ICanvas canvas, PathF path, Color color, float size)
    {
        canvas.StrokeColor = color;
        canvas.StrokeSize = size;
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeLineJoin = LineJoin.Round;
        canvas.DrawPath(path);
    }

    private void DrawFigure(ICanvas canvas, Color main, Color dark)
    {
        canvas.SaveState();
        canvas.ClipPath(DiscClip);
        canvas.Translate(0, (float)_breath);
        canvas.Scale(FigureScale, FigureScale);
        canvas.Translate(14, -70);

        canvas.FillColor = Ink;
        canvas.FillEllipse(30, 388, 392, 284);
        canvas.FillColor = Belly;
        canvas.FillEllipse(122, 432, 208, 240);
        canvas.FillColor = main;
        canvas.FillPath(Scarf);
        DrawRoundStroke(canvas, ScarfFolds, dark, 6);

        canvas.FillColor = Ink;
        canvas.FillEllipse(56, 122, 112, 112);
        canvas.FillEllipse(284, 122, 112, 112);
        canvas.FillColor = EarInside;
        canvas.FillEllipse(87, 153, 50, 50);
        canvas.FillEllipse(315, 153, 50, 50);

        var head = new RectF(66, 148, 320, 280);
        canvas.SaveState();
        canvas.SetFillPaint(HeadPaint, head);
        canvas.FillEllipse(head);
        canvas.RestoreState();

        canvas.FillColor = dark;
        canvas.FillPath(BackTail);
        DrawRoundStroke(canvas, BackTail, dark, 8);
        canvas.FillColor = main;
        canvas.FillPath(FrontTail);
        DrawRoundStroke(canvas, FrontTail, main, 8);
        DrawRoundStroke(canvas, Fringe, dark, 5);
        canvas.FillPath(Knot);
        DrawRoundStroke(canvas, Knot, dark, 6);

        canvas.FillColor = Ink;
        DrawEyePatch(canvas, 164, 22);
        DrawEyePatch(canvas, 288, -22);
        DrawEyes(canvas);

        canvas.FillColor = Cheek;
        canvas.FillEllipse(91, 324, 50, 32);
        canvas.FillEllipse(311, 324, 50, 32);

        canvas.FillColor = Ink;
        canvas.FillEllipse(207, 313, 38, 26);
        DrawRoundStroke(canvas, NoseLine, Ink, 5);
        DrawMouth(canvas);

        canvas.RestoreState();
    }

    private void DrawEyes(ICanvas canvas)
    {
        if (Mood == PandaMood.Delighted)
        {
            DrawRoundStroke(canvas, HappyEyeLeft, Colors.White, 9);
            DrawRoundStroke(canvas, HappyEyeRight, Colors.White, 9);
            return;
        }

        canvas.FillColor = Colors.White;
        canvas.FillEllipse(151, 256, 40, 40);
        canvas.FillEllipse(261, 256, 40, 40);
        canvas.FillColor = Ink;
        canvas.FillEllipse(158.5f, 262.5f, 31, 31);
        canvas.FillEllipse(262.5f, 262.5f, 31, 31);
        canvas.FillColor = Colors.White;
        canvas.FillEllipse(173.5f, 264.5f, 13, 13);
        canvas.FillEllipse(277.5f, 264.5f, 13, 13);
        canvas.FillEllipse(166, 282, 6, 6);
        canvas.FillEllipse(270, 282, 6, 6);
    }

    private void DrawMouth(ICanvas canvas)
    {
        if (Mood == PandaMood.Motivated)
        {
            DrawRoundStroke(canvas, EffortMouth, Ink, 7);
            canvas.FillColor = Sweat;
            canvas.FillPath(SweatDrop);
            DrawRoundStroke(canvas, SweatShine, Colors.White, 3.5f);
            return;
        }

        canvas.FillColor = Ink;
        canvas.FillPath(Smile);
        DrawRoundStroke(canvas, Smile, Ink, 5);
        canvas.FillColor = Tongue;
        canvas.FillEllipse(214, 361, 24, 14);
    }

    private void DrawCrown(ICanvas canvas)
    {
        canvas.SaveState();
        canvas.Translate(43, -30 + (float)_crown);
        canvas.Rotate(-8, 32, 22);
        canvas.Scale(CrownScale, CrownScale);

        canvas.SaveState();
        canvas.SetShadow(new SizeF(0, 3), 4, CrownShadow);
        canvas.SetFillPaint(CrownPaint, new RectF(3, 2, 38, 24));
        canvas.FillPath(CrownShape);
        canvas.RestoreState();

        canvas.StrokeColor = CrownEdge;
        canvas.StrokeSize = 1.5f;
        canvas.StrokeLineJoin = LineJoin.Round;
        canvas.DrawPath(CrownShape);

        canvas.FillColor = CrownJewel;
        canvas.FillEllipse(3, 3, 6, 6);
        canvas.FillEllipse(19, -0.2f, 6, 6);
        canvas.FillEllipse(35, 3, 6, 6);
        canvas.RestoreState();
    }

    private void UpdateIdleAnimation()
    {
        this.AbortAnimation(IdleName);
        _breath = 0;
        _crown = 0;

        if (!Motion.IsEnabled || Handler is null)
        {
            Invalidate();
            return;
        }

        var idle = new Animation(
            progress =>
            {
                _breath = Wave(progress, BreathCycles, BreathDepth);
                _crown = Wave(progress, CrownCycles, CrownDepth);
                Invalidate();
            },
            0,
            1);
        idle.Commit(this, IdleName, IdleRate, IdleLength, Easing.Linear, repeat: () => true);
    }
}
