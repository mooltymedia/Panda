using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Panda.Services;

namespace Panda.Views;

public partial class CelebrationView : UserControl
{
    public static readonly DependencyProperty IsAnimatedProperty = DependencyProperty.Register(
        nameof(IsAnimated), typeof(bool), typeof(CelebrationView), new PropertyMetadata(true));

    private const int LeafCount = 90;

    public CelebrationView()
    {
        InitializeComponent();
    }

    public bool IsAnimated
    {
        get => (bool)GetValue(IsAnimatedProperty);
        set => SetValue(IsAnimatedProperty, value);
    }

    private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        Leaves.Children.Clear();
        if (e.NewValue is not true || !IsAnimated)
        {
            return;
        }

        var pop = new DoubleAnimation(0.7, 1, TimeSpan.FromSeconds(0.45))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.6 },
        };
        PanelScale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        PanelScale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => LeafEffects.Rain(Leaves, LeafCount));
    }
}
