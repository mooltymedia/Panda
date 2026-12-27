using Panda.Core.ViewModels;

namespace Panda.Mobile.Views;

public partial class HouseholdView : ContentView
{
    public HouseholdView()
    {
        InitializeComponent();
    }

    private void OnCategoryTapped(object? sender, TappedEventArgs e)
    {
        if (BindingContext is HouseholdViewModel household && sender is BindableObject { BindingContext: CategoryEditViewModel category })
        {
            household.SelectCategoryCommand.Execute(category);
        }
    }
}
