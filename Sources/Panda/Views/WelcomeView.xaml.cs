using System.Windows;
using System.Windows.Controls;

namespace Panda.Views;

public partial class WelcomeView : UserControl
{
    public static readonly DependencyProperty IsAnimatedProperty = DependencyProperty.Register(
        nameof(IsAnimated), typeof(bool), typeof(WelcomeView), new PropertyMetadata(true));

    public WelcomeView()
    {
        InitializeComponent();
    }

    public bool IsAnimated
    {
        get => (bool)GetValue(IsAnimatedProperty);
        set => SetValue(IsAnimatedProperty, value);
    }
}
