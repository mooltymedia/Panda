namespace Panda.Mobile.Views;

public partial class WelcomeView : ContentView
{
    public WelcomeView()
    {
        InitializeComponent();
    }

    public async void ScrollToTop() => await Scroll.ScrollToAsync(0, 0, false);
}
