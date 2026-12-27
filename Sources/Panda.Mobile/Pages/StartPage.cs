using Panda.Mobile.Controls;

namespace Panda.Mobile.Pages;

public sealed class StartPage : ContentPage
{
    private readonly Label _message = new()
    {
        TextColor = Colors.White,
        FontSize = 15,
        HorizontalTextAlignment = TextAlignment.Center,
        Margin = new Thickness(32, 0),
        IsVisible = false,
    };

    public StartPage()
    {
        BackgroundColor = Color.FromArgb("#63CE8B");
        Content = new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.Center,
            Spacing = 18,
            Children =
            {
                new PandaAvatar { WidthRequest = 170, HeightRequest = 170, HorizontalOptions = LayoutOptions.Center },
                _message,
            },
        };
    }

    public void ShowError(string message)
    {
        _message.Text = message;
        _message.IsVisible = true;
    }
}
