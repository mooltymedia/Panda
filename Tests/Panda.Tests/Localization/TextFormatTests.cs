using Panda.Core.Localization;
using Panda.Core.Weeks;
using Panda.Tests.ViewModels;

namespace Panda.Tests.Localization;

[Collection(TestApp.Collection)]
public sealed class TextFormatTests
{
    [Fact]
    public void Points_InFrench_TreatsZeroAsSingular()
    {
        TextFormat.Use(AppLanguages.FromCode(AppLanguages.French));

        Assert.Equal("0 point", TextFormat.Points(0));
        Assert.Equal("1 point", TextFormat.Points(1));
        Assert.Equal("2 points", TextFormat.Points(2));
        Assert.Equal("1 tâche", TextFormat.Chores(1));
        Assert.Equal("11 tâches", TextFormat.Chores(11));
        Assert.Equal("+4", TextFormat.Gain(4));
    }

    [Fact]
    public void WeekRange_NamesTheMonthOnceWhenTheWeekStaysInTheSameMonth()
    {
        TextFormat.Use(AppLanguages.FromCode(AppLanguages.French));

        Assert.Equal("du lundi 21 au dimanche 27 décembre", TextFormat.WeekRange(Week.Of(new DateOnly(2026, 12, 23))));
        Assert.Equal("du lundi 28 décembre au dimanche 3 janvier", TextFormat.WeekRange(Week.Of(new DateOnly(2026, 12, 30))));
    }

    [Fact]
    public void Days_AreWrittenInTheLanguageInUse()
    {
        TextFormat.Use(AppLanguages.FromCode(AppLanguages.French));

        Assert.Equal("Mercredi 23 décembre", TextFormat.LongDay(new DateOnly(2026, 12, 23)));
        Assert.Equal("23/12", TextFormat.ShortDay(new DateOnly(2026, 12, 23)));
        Assert.Equal("17:05", TextFormat.Time(new DateTimeOffset(2026, 12, 23, 17, 5, 0, TimeSpan.Zero)));

        try
        {
            TextFormat.Use(AppLanguages.FromCode(AppLanguages.English));

            Assert.Equal("Wednesday, December 23", TextFormat.LongDay(new DateOnly(2026, 12, 23)));
            Assert.Equal("12/23", TextFormat.ShortDay(new DateOnly(2026, 12, 23)));
            Assert.Equal("5:05 PM", TextFormat.Time(new DateTimeOffset(2026, 12, 23, 17, 5, 0, TimeSpan.Zero)));
            Assert.Equal("1 point", TextFormat.Points(1));
            Assert.Equal("0 chores", TextFormat.Chores(0));
        }
        finally
        {
            TextFormat.Use(AppLanguages.FromCode(AppLanguages.French));
        }
    }

    [Fact]
    public void Strings_ExistInBothLanguages()
    {
        var french = AppLanguages.FromCode(AppLanguages.French);
        var english = AppLanguages.FromCode(AppLanguages.English);
        var keys = typeof(Strings)
            .GetProperties()
            .Where(property => property.PropertyType == typeof(string))
            .Select(property => property.Name)
            .ToList();

        Assert.NotEmpty(keys);
        foreach (var key in keys)
        {
            var frenchText = Strings.ResourceManager.GetString(key, System.Globalization.CultureInfo.GetCultureInfo(french.CultureName));
            var englishText = Strings.ResourceManager.GetString(key, System.Globalization.CultureInfo.GetCultureInfo(english.CultureName));

            Assert.False(string.IsNullOrWhiteSpace(frenchText), key);
            Assert.False(string.IsNullOrWhiteSpace(englishText), key);
        }

        Assert.NotEqual(
            Strings.ResourceManager.GetString(nameof(Strings.Nav_Home), System.Globalization.CultureInfo.GetCultureInfo(french.CultureName)),
            Strings.ResourceManager.GetString(nameof(Strings.Nav_Home), System.Globalization.CultureInfo.GetCultureInfo(english.CultureName)));
    }
}
