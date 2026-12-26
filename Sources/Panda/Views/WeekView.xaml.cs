using System.Windows;
using System.Windows.Controls;

namespace Panda.Views;

public partial class WeekView : UserControl
{
    public static readonly DependencyProperty IsAnimatedProperty = DependencyProperty.Register(
        nameof(IsAnimated), typeof(bool), typeof(WeekView), new PropertyMetadata(true));

    public WeekView()
    {
        InitializeComponent();
    }

    public bool IsAnimated
    {
        get => (bool)GetValue(IsAnimatedProperty);
        set => SetValue(IsAnimatedProperty, value);
    }
}
