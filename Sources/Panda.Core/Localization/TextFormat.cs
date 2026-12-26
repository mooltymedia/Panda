using System.Globalization;
using Panda.Core.Weeks;

namespace Panda.Core.Localization;

public static class TextFormat
{
    static TextFormat() => Use(AppLanguages.All[0]);

    public static AppLanguage Language { get; private set; } = AppLanguages.All[0];

    public static CultureInfo Culture { get; private set; } = CultureInfo.InvariantCulture;

    private static bool IsFrench => Language.Code == AppLanguages.French;

    public static void Use(AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);

        Language = language;
        Culture = CultureInfo.GetCultureInfo(language.CultureName);
        Strings.Culture = Culture;
    }

    public static string Fill(string template, params object?[] values) => string.Format(Culture, template, values);

    public static string Count(int count, string singular, string plural) =>
        Fill(IsSingular(count) ? singular : plural, count);

    public static string Points(int points) => Count(points, Strings.Count_Points_One, Strings.Count_Points_Other);

    public static string Chores(int count) => Count(count, Strings.Count_Chores_One, Strings.Count_Chores_Other);

    public static string Gain(int points) => Fill(Strings.Format_Gain, points);

    public static string WeekRange(Week week) =>
        Fill(week.Start.Month == week.End.Month ? Strings.Week_Range_SameMonth : Strings.Week_Range, week.Start, week.End);

    public static string ShortDay(DateOnly day) => Fill(Strings.Format_ShortDay, day);

    public static string LongDay(DateOnly day) => Capitalize(Fill(Strings.Format_LongDay, day));

    public static string Time(DateTimeOffset localInstant) => Fill(Strings.Format_Time, localInstant);

    public static bool IsSingular(int count) => count == 1 || (count == 0 && IsFrench);

    private static string Capitalize(string text) =>
        text.Length == 0 ? text : string.Concat(char.ToUpper(text[0], Culture).ToString(), text.AsSpan(1));
}
