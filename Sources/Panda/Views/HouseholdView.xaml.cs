using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Panda.Core.ViewModels;

namespace Panda.Views;

public partial class HouseholdView : UserControl
{
    public static readonly DependencyProperty IsAnimatedProperty = DependencyProperty.Register(
        nameof(IsAnimated), typeof(bool), typeof(HouseholdView), new PropertyMetadata(true));

    public HouseholdView()
    {
        InitializeComponent();
        Version.Text = $"{AppInfo.Name} {AppInfo.Version}";
    }

    public bool IsAnimated
    {
        get => (bool)GetValue(IsAnimatedProperty);
        set => SetValue(IsAnimatedProperty, value);
    }

    private void OnNewChoreKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is HouseholdViewModel viewModel && viewModel.AddChoreCommand.CanExecute(null))
        {
            e.Handled = true;
            viewModel.AddChoreCommand.Execute(null);
        }
    }
}
