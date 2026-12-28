using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Panda.Converters;
using Panda.Core.Household;
using Panda.Core.ViewModels;

namespace Panda.Controls;

public partial class PandaAvatar : UserControl
{
    public static readonly DependencyProperty MainProperty = DependencyProperty.Register(
        nameof(Main), typeof(string), typeof(PandaAvatar), new PropertyMetadata(MemberColors.All[0].Main, OnLookChanged));

    public static readonly DependencyProperty LightProperty = DependencyProperty.Register(
        nameof(Light), typeof(string), typeof(PandaAvatar), new PropertyMetadata(MemberColors.All[0].Light, OnLookChanged));

    public static readonly DependencyProperty DarkProperty = DependencyProperty.Register(
        nameof(Dark), typeof(string), typeof(PandaAvatar), new PropertyMetadata(MemberColors.All[0].Dark, OnLookChanged));

    public static readonly DependencyProperty MoodProperty = DependencyProperty.Register(
        nameof(Mood), typeof(PandaMood), typeof(PandaAvatar), new PropertyMetadata(PandaMood.Happy, OnLookChanged));

    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(PandaAvatar), new PropertyMetadata(false, OnLookChanged));

    public static readonly DependencyProperty ShowCrownProperty = DependencyProperty.Register(
        nameof(ShowCrown), typeof(bool), typeof(PandaAvatar), new PropertyMetadata(false, OnLookChanged));

    public static readonly DependencyProperty IsAnimatedProperty = DependencyProperty.Register(
        nameof(IsAnimated), typeof(bool), typeof(PandaAvatar), new PropertyMetadata(true, OnAnimatedChanged));

    private static readonly TimeSpan BreathDuration = TimeSpan.FromSeconds(1.8);
    private static readonly TimeSpan CrownDuration = TimeSpan.FromSeconds(1.2);

    public PandaAvatar()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateIdleAnimations();
        Unloaded += (_, _) => StopIdleAnimations();
        Refresh();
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

    public bool IsAnimated
    {
        get => (bool)GetValue(IsAnimatedProperty);
        set => SetValue(IsAnimatedProperty, value);
    }

    public void Jump()
    {
        if (!IsAnimated)
        {
            return;
        }

        var shift = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(0.6) };
        shift.KeyFrames.Add(new EasingDoubleKeyFrame(-20, KeyTime.FromPercent(0.3), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        shift.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(0.6), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        shift.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1)));
        JumpShift.BeginAnimation(TranslateTransform.YProperty, shift);

        var scale = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(0.6) };
        scale.KeyFrames.Add(new EasingDoubleKeyFrame(1.05, KeyTime.FromPercent(0.3)));
        scale.KeyFrames.Add(new EasingDoubleKeyFrame(0.97, KeyTime.FromPercent(0.6)));
        scale.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(1), new BackEase { EasingMode = EasingMode.EaseOut }));
        JumpScale.BeginAnimation(ScaleTransform.ScaleXProperty, scale);
        JumpScale.BeginAnimation(ScaleTransform.ScaleYProperty, scale);
    }

    private static void OnLookChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((PandaAvatar)sender).Refresh();

    private static void OnAnimatedChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((PandaAvatar)sender).UpdateIdleAnimations();

    private static Visibility Show(bool isShown) => isShown ? Visibility.Visible : Visibility.Collapsed;

    private void Refresh()
    {
        var main = HexColors.ToBrush(Main);
        var dark = HexColors.ToBrush(Dark);

        Scarf.Fill = main;
        Ring.Stroke = main;
        ActiveRing.Stroke = main;
        ScarfFolds.Stroke = dark;
        BackTail.Fill = dark;
        BackTail.Stroke = dark;
        FrontTail.Fill = main;
        FrontTail.Stroke = main;
        Fringe.Stroke = dark;
        Knot.Fill = main;
        Knot.Stroke = dark;
        DiscStop.Color = HexColors.ToColor(Light);

        ActiveRing.Visibility = Show(IsActive);
        Crown.Visibility = Show(ShowCrown);

        OpenEyes.Visibility = Show(Mood != PandaMood.Delighted);
        HappyEyes.Visibility = Show(Mood == PandaMood.Delighted);
        BigSmile.Visibility = Show(Mood != PandaMood.Motivated);
        Effort.Visibility = Show(Mood == PandaMood.Motivated);
    }

    private void UpdateIdleAnimations()
    {
        if (!IsAnimated || !IsLoaded)
        {
            StopIdleAnimations();
            return;
        }

        Breath.BeginAnimation(TranslateTransform.YProperty, CreateLoop(-4, BreathDuration));
        CrownShift.BeginAnimation(TranslateTransform.YProperty, CreateLoop(-5, CrownDuration));
    }

    private void StopIdleAnimations()
    {
        Breath.BeginAnimation(TranslateTransform.YProperty, null);
        CrownShift.BeginAnimation(TranslateTransform.YProperty, null);
    }

    private static DoubleAnimation CreateLoop(double to, TimeSpan duration) => new(0, to, duration)
    {
        AutoReverse = true,
        RepeatBehavior = RepeatBehavior.Forever,
        EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
    };
}
