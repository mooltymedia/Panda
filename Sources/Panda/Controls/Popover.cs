using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Panda.Core.Localization;

namespace Panda.Controls;

public class Popover : ContentControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(Popover), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty CloseCommandProperty = DependencyProperty.Register(
        nameof(CloseCommand), typeof(ICommand), typeof(Popover), new PropertyMetadata(null));

    public static readonly DependencyProperty IsAnimatedProperty = DependencyProperty.Register(
        nameof(IsAnimated), typeof(bool), typeof(Popover), new PropertyMetadata(true));

    public static readonly DependencyProperty PanelWidthProperty = DependencyProperty.Register(
        nameof(PanelWidth), typeof(double), typeof(Popover), new PropertyMetadata(480d));

    private readonly ScaleTransform _scale = new(1, 1);

    public Popover()
    {
        IsVisibleChanged += OnVisibleChanged;
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public ICommand? CloseCommand
    {
        get => (ICommand?)GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }

    public bool IsAnimated
    {
        get => (bool)GetValue(IsAnimatedProperty);
        set => SetValue(IsAnimatedProperty, value);
    }

    public double PanelWidth
    {
        get => (double)GetValue(PanelWidthProperty);
        set => SetValue(PanelWidthProperty, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        if (GetTemplateChild("PART_Backdrop") is UIElement backdrop)
        {
            backdrop.MouseLeftButtonDown += OnBackdropClick;
        }

        if (GetTemplateChild("PART_Close") is Button close)
        {
            close.ToolTip = Strings.Common_Close;
            AutomationProperties.SetName(close, Strings.Common_Close);
        }

        if (GetTemplateChild("PART_Panel") is FrameworkElement panel)
        {
            panel.RenderTransformOrigin = new Point(0.5, 0.5);
            panel.RenderTransform = _scale;
        }
    }

    private void OnBackdropClick(object sender, MouseButtonEventArgs e)
    {
        if (CloseCommand is { } command && command.CanExecute(null))
        {
            command.Execute(null);
            e.Handled = true;
        }
    }

    private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is not true || !IsAnimated)
        {
            return;
        }

        var pop = new DoubleAnimation(0.9, 1, TimeSpan.FromSeconds(0.25))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 },
        };
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
    }
}