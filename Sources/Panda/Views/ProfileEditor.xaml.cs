using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Panda.Core.ViewModels;

namespace Panda.Views;

public partial class ProfileEditor : UserControl
{
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(ProfileEditor), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ShowActivationProperty = DependencyProperty.Register(
        nameof(ShowActivation), typeof(bool), typeof(ProfileEditor), new PropertyMetadata(false));

    public static readonly DependencyProperty IsAnimatedProperty = DependencyProperty.Register(
        nameof(IsAnimated), typeof(bool), typeof(ProfileEditor), new PropertyMetadata(true));

    public ProfileEditor()
    {
        InitializeComponent();
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public bool ShowActivation
    {
        get => (bool)GetValue(ShowActivationProperty);
        set => SetValue(ShowActivationProperty, value);
    }

    public bool IsAnimated
    {
        get => (bool)GetValue(IsAnimatedProperty);
        set => SetValue(IsAnimatedProperty, value);
    }

    private void OnNameLostFocus(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProfileDraftViewModel profile)
        {
            profile.CommitNameCommand.Execute(null);
        }
    }

    private void OnNameKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && sender is TextBox box)
        {
            e.Handled = true;
            box.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
        }
    }
}
