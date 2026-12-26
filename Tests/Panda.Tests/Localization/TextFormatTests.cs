using System.Globalization;
using System.Text.RegularExpressions;
using Panda.Core.Localization;
using Panda.Core.Weeks;
using Panda.Tests.ViewModels;

namespace Panda.Tests.Localization;

[Collection(TestApp.Collection)]
public sealed partial class TextFormatTests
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
    public void Strings_ExistInEveryLanguage()
    {
        var keys = StringKeys();

        Assert.NotEmpty(keys);
        foreach (var language in AppLanguages.All)
        {
            foreach (var key in keys)
            {
                Assert.False(string.IsNullOrWhiteSpace(Text(key, language)), $"{key} ({language.Code})");
            }
        }

        Assert.Equal(
            AppLanguages.All.Count,
            AppLanguages.All.Select(language => Text(nameof(Strings.Settings_Title), language)).Distinct().Count());
    }

    [Fact]
    public void Strings_KeepTheSamePlaceholdersInEveryLanguage()
    {
        var french = AppLanguages.FromCode(AppLanguages.French);

        foreach (var key in StringKeys())
        {
            var expected = Placeholders(Text(key, french));
            foreach (var language in AppLanguages.All)
            {
                Assert.True(expected.SequenceEqual(Placeholders(Text(key, language))), $"{key} ({language.Code})");
            }
        }
    }

    [Fact]
    public void Formats_WorkInEveryLanguage()
    {
        var sameMonth = Week.Of(new DateOnly(2026, 12, 21));
        var twoMonths = Week.Of(new DateOnly(2026, 12, 28));

        try
        {
            foreach (var language in AppLanguages.All)
            {
                TextFormat.Use(language);

                Assert.Contains("21", TextFormat.WeekRange(sameMonth), StringComparison.Ordinal);
                Assert.Contains("27", TextFormat.WeekRange(sameMonth), StringComparison.Ordinal);
                Assert.Contains("28", TextFormat.WeekRange(twoMonths), StringComparison.Ordinal);
                Assert.Contains("26", TextFormat.LongDay(new DateOnly(2026, 12, 26)), StringComparison.Ordinal);
                Assert.Contains("26", TextFormat.ShortDay(new DateOnly(2026, 12, 26)), StringComparison.Ordinal);
                Assert.Contains("37", TextFormat.Time(new DateTimeOffset(2026, 12, 26, 20, 37, 0, TimeSpan.Zero)), StringComparison.Ordinal);
                Assert.StartsWith("3", TextFormat.Points(3), StringComparison.Ordinal);
                Assert.StartsWith("1", TextFormat.Chores(1), StringComparison.Ordinal);
            }

            TextFormat.Use(AppLanguages.FromCode(AppLanguages.German));
            Assert.Equal("Montag, 21. bis Sonntag, 27. Dezember", TextFormat.WeekRange(sameMonth));
            Assert.Equal("Samstag, 26. Dezember", TextFormat.LongDay(new DateOnly(2026, 12, 26)));

            TextFormat.Use(AppLanguages.FromCode(AppLanguages.Spanish));
            Assert.Equal("del lunes 21 al domingo 27 de diciembre", TextFormat.WeekRange(sameMonth));

            TextFormat.Use(AppLanguages.FromCode(AppLanguages.Portuguese));
            Assert.Equal("de segunda 21 a domingo 27 de dezembro", TextFormat.WeekRange(sameMonth));

            TextFormat.Use(AppLanguages.FromCode(AppLanguages.Italian));
            Assert.Equal("da lunedì 21 a domenica 27 dicembre", TextFormat.WeekRange(sameMonth));
        }
        finally
        {
            TextFormat.Use(AppLanguages.FromCode(AppLanguages.French));
        }
    }

    [Theory]
    [InlineData("de-DE", "de")]
    [InlineData("es-MX", "es")]
    [InlineData("pt-PT", "pt")]
    [InlineData("it-IT", "it")]
    [InlineData("fr-CA", "fr")]
    [InlineData("ja-JP", "en")]
    public void Resolve_OnAFirstLaunch_FollowsTheSystemLanguage(string systemCulture, string expected)
    {
        var language = AppLanguages.Resolve(null, hasExistingData: false, CultureInfo.GetCultureInfo(systemCulture));

        Assert.Equal(expected, language.Code);
    }

    [Fact]
    public void Resolve_KeepsTheChosenLanguage()
    {
        var language = AppLanguages.Resolve("it", hasExistingData: true, CultureInfo.GetCultureInfo("de-DE"));

        Assert.Equal(AppLanguages.Italian, language.Code);
        Assert.Equal(6, AppLanguages.All.Count);
    }

    private static List<string> StringKeys() =>
        [.. typeof(Strings).GetProperties().Where(property => property.PropertyType == typeof(string)).Select(property => property.Name)];

    private static string? Text(string key, AppLanguage language) =>
        Strings.ResourceManager.GetString(key, CultureInfo.GetCultureInfo(language.CultureName));

    private static List<string> Placeholders(string? text) =>
        [.. PlaceholderPattern().Matches(text ?? string.Empty).Select(match => match.Groups[1].Value).Distinct().Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"\{(\d+)")]
    private static partial Regex PlaceholderPattern();
}