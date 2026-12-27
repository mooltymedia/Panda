using Panda.Core.ViewModels;

namespace Panda.Mobile.Views;

public partial class RankingView : ContentView
{
    public RankingView()
    {
        InitializeComponent();
    }

    private void OnPeriodTapped(object? sender, TappedEventArgs e)
    {
        if (BindingContext is RankingViewModel ranking && sender is BindableObject { BindingContext: RankingPeriodViewModel period })
        {
            ranking.SelectPeriodCommand.Execute(period);
        }
    }
}
