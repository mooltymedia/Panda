using Panda.Core.ViewModels;
using Panda.Mobile.Services;

namespace Panda.Mobile.Views;

public partial class HouseholdView : ContentView
{
    public HouseholdView()
    {
        InitializeComponent();
        FieldReveal.Follow(NewChoreBox, NewChoreField);
    }

    private void OnCategoryTapped(object? sender, TappedEventArgs e)
    {
        if (BindingContext is HouseholdViewModel household && sender is BindableObject { BindingContext: CategoryEditViewModel category })
        {
            household.SelectCategoryCommand.Execute(category);
        }
    }
}
