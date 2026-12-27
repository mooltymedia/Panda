using System.Windows.Input;
using Panda.Mobile.Themes;

namespace Panda.Mobile.Controls;

public sealed class SwitchView : GraphicsView, IDrawable
{
    public static readonly BindableProperty IsOnProperty = BindableProperty.Create(
        nameof(IsOn), typeof(bool), typeof(SwitchView), false, BindingMode.TwoWay, propertyChanged: OnIsOnChanged);

    public static readonly BindableProperty OffColorProperty = BindableProperty.Create(
        nameof(OffColor), typeof(Color), typeof(SwitchView), Colors.LightGray, propertyChanged: OnLookChanged);

    public static readonly BindableProperty CommandProperty = BindableProperty.Create(
        nameof(Command), typeof(ICommand), typeof(SwitchView));

    private const string SlideName = "slide";

    private double _position;

    public SwitchView()
    {
        Drawable = this;
        WidthRequest = 50;
        HeightRequest = 30;
        HorizontalOptions = LayoutOptions.End;
        VerticalOptions = LayoutOptions.Center;
        SetDynamicResource(OffColorProperty, Palette.SwitchOff);

        var tap = new TapGestureRecognizer();
        tap.Tapped += OnTapped;
        GestureRecognizers.Add(tap);
    }

    public bool IsOn
    {
        get => (bool)GetValue(IsOnProperty);
        set => SetValue(IsOnProperty, value);
    }

    public Color OffColor
    {
        get => (Color)GetValue(OffColorProperty);
        set => SetValue(OffColorProperty, value);
    }

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        if (dirtyRect.Width <= 0 || dirtyRect.Height <= 0)
        {
            return;
        }

        var share = (float)_position;
        var off = OffColor ?? Colors.LightGray;
        var on = Palette.Accent;
        canvas.FillColor = new Color(
            off.Red + ((on.Red - off.Red) * share),
            off.Green + ((on.Green - off.Green) * share),
            off.Blue + ((on.Blue - off.Blue) * share));
        canvas.FillRoundedRectangle(dirtyRect, dirtyRect.Height / 2);

        var size = dirtyRect.Height - 6;
        var travel = dirtyRect.Width - size - 6;
        canvas.SaveState();
        canvas.SetShadow(new SizeF(0, 1), 3, Color.FromArgb("#40000000"));
        canvas.FillColor = Colors.White;
        canvas.FillEllipse(dirtyRect.X + 3 + (travel * share), dirtyRect.Y + 3, size, size);
        canvas.RestoreState();
    }

    private static void OnLookChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((SwitchView)bindable).Invalidate();

    private static void OnIsOnChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((SwitchView)bindable).Slide();

    private void OnTapped(object? sender, TappedEventArgs e)
    {
        if (Command is null)
        {
            IsOn = !IsOn;
        }
        else if (Command.CanExecute(null))
        {
            Command.Execute(null);
        }
    }

    private void Slide()
    {
        var target = IsOn ? 1.0 : 0.0;
        this.AbortAnimation(SlideName);

        if (!Motion.IsEnabled || Handler is null)
        {
            _position = target;
            Invalidate();
            return;
        }

        var slide = new Animation(
            value =>
            {
                _position = value;
                Invalidate();
            },
            _position,
            target,
            Easing.CubicOut);
        slide.Commit(this, SlideName, 16, 160);
    }
}
