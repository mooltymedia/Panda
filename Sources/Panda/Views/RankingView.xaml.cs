using System.Windows;
using System.Windows.Controls;

namespace Panda.Views;

public partial class RankingView : UserControl
{
    public static readonly DependencyProperty IsAnimatedProperty = DependencyProperty.Register(
        nameof(IsAnimated), typeof(bool), typeof(RankingView), new PropertyMetadata(true));

    public RankingView()
    {
        InitializeComponent();
    }

    public bool IsAnimated
    {
        get => (bool)GetValue(IsAnimatedProperty);
        set => SetValue(IsAnimatedProperty, value);
    }
}
