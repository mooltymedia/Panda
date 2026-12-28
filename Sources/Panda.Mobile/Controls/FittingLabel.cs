namespace Panda.Mobile.Controls;

public sealed class FittingLabel : Label
{
    public static readonly BindableProperty LargestFontProperty = BindableProperty.Create(
        nameof(LargestFont), typeof(double), typeof(FittingLabel), 17d, propertyChanged: (label, _, _) => ((FittingLabel)label).Refit());

    public static readonly BindableProperty SmallestFontProperty = BindableProperty.Create(
        nameof(SmallestFont), typeof(double), typeof(FittingLabel), 13d, propertyChanged: (label, _, _) => ((FittingLabel)label).Refit());

    private const double RoundingMargin = 1;
    private const double FontStep = 0.5;

    private double _fittedWidth;
    private string? _fittedText;

    public FittingLabel()
    {
        MaxLines = 1;
        LineBreakMode = LineBreakMode.TailTruncation;
        FontSize = LargestFont;
        SizeChanged += (_, _) => Fit();
    }

    public double LargestFont
    {
        get => (double)GetValue(LargestFontProperty);
        set => SetValue(LargestFontProperty, value);
    }

    public double SmallestFont
    {
        get => (double)GetValue(SmallestFontProperty);
        set => SetValue(SmallestFontProperty, value);
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == nameof(Text))
        {
            Fit();
        }
    }

    private void Refit()
    {
        _fittedText = null;
        Fit();
    }

    private void Fit()
    {
        if (Handler is null || Width <= 0 || string.IsNullOrEmpty(Text) || (Math.Abs(Width - _fittedWidth) < 1 && Text == _fittedText))
        {
            return;
        }

        _fittedWidth = Width;
        _fittedText = Text;
        var available = Width;
        var size = LargestFont;
        FontSize = size;
        while (size > SmallestFont && Measure(double.PositiveInfinity, double.PositiveInfinity).Width + RoundingMargin > available)
        {
            size = Math.Max(SmallestFont, size - FontStep);
            FontSize = size;
        }
    }
}
