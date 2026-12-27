using System.Windows.Input;
using Microsoft.Maui.Controls.Shapes;
using Panda.Mobile.Themes;

namespace Panda.Mobile.Controls;

[ContentProperty(nameof(Body))]
public sealed class Sheet : Grid
{
    public static readonly BindableProperty IsOpenProperty = BindableProperty.Create(
        nameof(IsOpen), typeof(bool), typeof(Sheet), false, propertyChanged: OnIsOpenChanged);

    public static readonly BindableProperty CloseCommandProperty = BindableProperty.Create(
        nameof(CloseCommand), typeof(ICommand), typeof(Sheet));

    public static readonly BindableProperty BodyProperty = BindableProperty.Create(
        nameof(Body), typeof(View), typeof(Sheet), propertyChanged: OnBodyChanged);

    private const double TallestShare = 0.72;

    private readonly BoxView _dim = new();
    private readonly Border _panel;
    private readonly ScrollView _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Never };

    public Sheet()
    {
        IsVisible = false;
        SafeAreaEdges = SafeAreaEdges.None;

        _dim.SetDynamicResource(BoxView.ColorProperty, Palette.Overlay);
        var tap = new TapGestureRecognizer();
        tap.Tapped += OnDimTapped;
        _dim.GestureRecognizers.Add(tap);

        var handle = new BoxView
        {
            WidthRequest = 44,
            HeightRequest = 5,
            CornerRadius = 2.5,
            HorizontalOptions = LayoutOptions.Center,
            Margin = new Thickness(0, 0, 0, 14),
        };
        handle.SetDynamicResource(BoxView.ColorProperty, Palette.Line);

        var content = new Grid { RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto)] };
        content.Add(handle, 0, 0);
        content.Add(_scroll, 0, 1);

        _panel = new Border
        {
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(28, 28, 0, 0) },
            Padding = new Thickness(22, 10, 22, 26),
            VerticalOptions = LayoutOptions.End,
            SafeAreaEdges = SafeAreaEdges.All,
            Content = content,
        };
        _panel.SetDynamicResource(BackgroundColorProperty, Palette.Card);

        Children.Add(_dim);
        Children.Add(_panel);
        SizeChanged += OnSizeChanged;
    }

    public event EventHandler? Dismissed;

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public ICommand? CloseCommand
    {
        get => (ICommand?)GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }

    public View? Body
    {
        get => (View?)GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    public void Dismiss()
    {
        if (CloseCommand is { } command && command.CanExecute(null))
        {
            command.Execute(null);
        }

        Dismissed?.Invoke(this, EventArgs.Empty);
    }

    private static void OnBodyChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((Sheet)bindable)._scroll.Content = newValue as View;

    private static void OnIsOpenChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((Sheet)bindable).Show((bool)newValue);

    private void OnDimTapped(object? sender, TappedEventArgs e) => Dismiss();

    private void OnSizeChanged(object? sender, EventArgs e)
    {
        if (Height > 0)
        {
            _scroll.MaximumHeightRequest = Height * TallestShare;
        }
    }

    private void Show(bool isOpen)
    {
        _panel.CancelAnimations();
        _dim.CancelAnimations();
        IsVisible = isOpen;

        if (!isOpen || !Motion.IsEnabled || Handler is null)
        {
            _panel.TranslationY = 0;
            _dim.Opacity = 1;
            return;
        }

        _panel.TranslationY = 80;
        _dim.Opacity = 0;
        _ = _panel.TranslateToAsync(0, 0, 220, Easing.CubicOut);
        _ = _dim.FadeToAsync(1, 160, Easing.Linear);
    }
}
