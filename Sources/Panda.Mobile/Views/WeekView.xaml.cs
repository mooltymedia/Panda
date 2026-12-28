using Panda.Core.ViewModels;

namespace Panda.Mobile.Views;

public partial class WeekView : ContentView
{
    public WeekView()
    {
        InitializeComponent();
    }

    private void OnFilterTapped(object? sender, TappedEventArgs e)
    {
        if (BindingContext is WeekViewModel week && sender is BindableObject { BindingContext: WeekFilterViewModel filter })
        {
            week.SelectFilterCommand.Execute(filter);
        }
    }

    private void OnRemoveTapped(object? sender, TappedEventArgs e)
    {
        if (BindingContext is WeekViewModel week && sender is BindableObject { BindingContext: WeekTickViewModel tick })
        {
            week.AskRemoveCommand.Execute(tick);
        }
    }
}
