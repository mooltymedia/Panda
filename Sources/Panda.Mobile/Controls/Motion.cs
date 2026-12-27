namespace Panda.Mobile.Controls;

public static class Motion
{
    private static bool _isEnabled = true;

    public static event EventHandler? Changed;

    public static bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled == value)
            {
                return;
            }

            _isEnabled = value;
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }

    public static async Task PopAsync(VisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (!IsEnabled)
        {
            return;
        }

        await element.ScaleToAsync(0.95, 70, Easing.CubicOut);
        await element.ScaleToAsync(1, 140, Easing.SpringOut);
    }
}
