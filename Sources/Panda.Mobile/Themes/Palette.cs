using Microsoft.Maui.Controls.Shapes;

namespace Panda.Mobile.Themes;

public static class Palette
{
    public const string Background = nameof(Background);
    public const string Card = nameof(Card);
    public const string Text = nameof(Text);
    public const string Muted = nameof(Muted);
    public const string Line = nameof(Line);
    public const string Rail = nameof(Rail);
    public const string Chip = nameof(Chip);
    public const string SwitchOff = nameof(SwitchOff);
    public const string HeroText = nameof(HeroText);
    public const string HeroBubble = nameof(HeroBubble);
    public const string Overlay = nameof(Overlay);
    public const string Hero = nameof(Hero);
    public const string SoftShadow = nameof(SoftShadow);
    public const string Selected = nameof(Selected);

    public static Color Accent { get; } = Color.FromArgb("#2FA872");

    public static Color AccentLight { get; } = Color.FromArgb("#5FD08C");

    public static void Apply(ResourceDictionary resources, bool isDark)
    {
        ArgumentNullException.ThrowIfNull(resources);

        resources[Selected] = Accent;
        resources[Background] = Pick(isDark, "#F2F7F0", "#12151A");
        resources[Card] = Pick(isDark, "#FFFFFF", "#1C2129");
        resources[Text] = Pick(isDark, "#1E2430", "#F1F4F6");
        resources[Muted] = Pick(isDark, "#6C7586", "#97A1B2");
        resources[Line] = Pick(isDark, "#E4EBE2", "#2A313B");
        resources[Rail] = Pick(isDark, "#FFFFFF", "#171B22");
        resources[Chip] = Pick(isDark, "#F3F6F2", "#252B35");
        resources[SwitchOff] = Pick(isDark, "#C9D2CC", "#414B59");
        resources[HeroText] = Pick(isDark, "#14402B", "#DDF6E6");
        resources[HeroBubble] = new SolidColorBrush(Pick(isDark, "#47FFFFFF", "#0DFFFFFF"));
        resources[Overlay] = Pick(isDark, "#8C1E2430", "#B3000000");
        resources[Hero] = new LinearGradientBrush(
            [
                new GradientStop(Pick(isDark, "#E3F8E6", "#1D4734"), 0),
                new GradientStop(Pick(isDark, "#BFEDD0", "#143227"), 1),
            ],
            new Point(0, 0),
            new Point(1, 0.6));
        resources[SoftShadow] = new Shadow
        {
            Brush = new SolidColorBrush(isDark ? Colors.Black : Color.FromArgb("#1E3C28")),
            Offset = new Point(0, 6),
            Radius = 16,
            Opacity = isDark ? 0.4f : 0.14f,
        };
    }

    public static RoundRectangle Rounded(double radius) => new() { CornerRadius = new CornerRadius(radius) };

    private static Color Pick(bool isDark, string light, string dark) => Color.FromArgb(isDark ? dark : light);
}
