using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Panda.Core.Chores;
using Panda.Core.Household;
using Panda.Core.Localization;
using Panda.Core.Stats;
using Panda.Core.Weeks;

namespace Panda.Core.ViewModels;

public partial class RankingViewModel : ObservableObject
{
    private const int DefaultWeeks = 5;
    private const int QuarterWeeks = 13;
    private const int YearWeeks = 52;

    private readonly HouseholdSession _session;
    private readonly IChoreRepository _chores;
    private readonly IStatsService _stats;
    private readonly TimeProvider _timeProvider;
    private int _weeks = DefaultWeeks;

    public RankingViewModel(HouseholdSession session, IChoreRepository chores, IStatsService stats, TimeProvider timeProvider)
    {
        _session = session;
        _chores = chores;
        _stats = stats;
        _timeProvider = timeProvider;
    }

    public ObservableCollection<RankingPeriodViewModel> Periods { get; } = [];

    public ObservableCollection<WeekTotalViewModel> Totals { get; } = [];

    public ObservableCollection<CategoryShareViewModel> Categories { get; } = [];

    [ObservableProperty]
    public partial PlayerViewModel? Champion { get; set; }

    [ObservableProperty]
    public partial string LastWeekTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LastWeekScore { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string StreakText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<string> Labels { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ChartSeries> WeeklySeries { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ChartSeries> CumulativeSeries { get; set; } = [];

    [ObservableProperty]
    public partial bool HasCategories { get; set; }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        var members = _session.Members;
        var current = Week.Of(DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime));

        Periods.Clear();
        Periods.Add(new RankingPeriodViewModel(DefaultWeeks, Strings.Ranking_Period_Weeks, _weeks == DefaultWeeks));
        Periods.Add(new RankingPeriodViewModel(QuarterWeeks, Strings.Ranking_Period_Quarter, _weeks == QuarterWeeks));
        Periods.Add(new RankingPeriodViewModel(YearWeeks, Strings.Ranking_Period_Year, _weeks == YearWeeks));

        var weekly = await _stats.GetWeeklySeriesAsync(current, _weeks, cancellationToken);
        var cumulative = await _stats.GetCumulativeSeriesAsync(current, _weeks, cancellationToken);

        Labels = [.. weekly.Select(week => TextFormat.ShortDay(week.Week.Start))];
        WeeklySeries = [.. members.Select(member => CreateSeries(member, weekly))];
        CumulativeSeries = [.. members.Select(member => CreateSeries(member, cumulative))];

        Totals.Clear();
        foreach (var member in members)
        {
            var color = MemberColors.Find(member.Color);
            Totals.Add(new WeekTotalViewModel(member.Name, color.Main, color.Light, TextFormat.Points(cumulative[^1].For(member.Id))));
        }

        await LoadLastWeekAsync(current, members, cancellationToken);
        await LoadCategoriesAsync(weekly[0].Week.Start, current.End, members, cancellationToken);
    }

    [RelayCommand]
    private Task SelectPeriodAsync(RankingPeriodViewModel? period)
    {
        _weeks = period?.Weeks ?? _weeks;
        return RefreshAsync();
    }

    private static ChartSeries CreateSeries(Member member, IReadOnlyList<WeekPoints> weeks) =>
        new(member.Name, MemberColors.Find(member.Color).Main, [.. weeks.Select(week => (double)week.For(member.Id))]);

    private async Task LoadLastWeekAsync(Week current, IReadOnlyList<Member> members, CancellationToken cancellationToken)
    {
        var points = (await _stats.GetWeeklySeriesAsync(current.Previous, 1, cancellationToken))[0];
        var standing = WeekStanding.From(points.Points);
        var champion = members.FirstOrDefault(member => member.Id == standing.LeaderId);

        Champion = champion is null
            ? null
            : new PlayerViewModel(champion) { IsLeader = true, Mood = PandaMood.Delighted, Points = points.For(champion.Id) };
        LastWeekTitle = champion is not null
            ? TextFormat.Fill(Strings.Ranking_LastWeek_Winner_Format, champion.Name)
            : points.Points.Values.Sum() > 0 ? Strings.Ranking_LastWeek_Tie : Strings.Ranking_LastWeek_None;
        LastWeekScore = points.Points.Values.Sum() == 0
            ? string.Empty
            : string.Join("  ·  ", members.Select(member => TextFormat.Fill(Strings.Ranking_Score_Format, member.Name, points.For(member.Id))));

        var streak = await _stats.GetWinStreakAsync(current, cancellationToken);
        StreakText = streak is { Weeks: > 1 } && champion is not null
            ? TextFormat.Fill(Strings.Ranking_Streak_Format, streak.Weeks)
            : string.Empty;
    }

    private async Task LoadCategoriesAsync(DateOnly firstDay, DateOnly lastDay, IReadOnlyList<Member> members, CancellationToken cancellationToken)
    {
        var categories = (await _chores.GetCategoriesAsync(_session.Language, includeHidden: true, cancellationToken))
            .ToDictionary(category => category.Id, StringComparer.Ordinal);
        var points = await _stats.GetCategoryPointsAsync(firstDay, lastDay, cancellationToken);

        Categories.Clear();
        foreach (var item in points.OrderByDescending(item => item.Total))
        {
            if (!categories.TryGetValue(item.CategoryId, out var category) || item.Total == 0 || members.Count == 0)
            {
                continue;
            }

            var left = item.For(members[0].Id);
            var right = members.Count > 1 ? item.For(members[1].Id) : 0;
            Categories.Add(new CategoryShareViewModel
            {
                Name = category.Name,
                Icon = category.Icon,
                Color = category.Color,
                ColorLight = category.ColorLight,
                LeftText = left.ToString(TextFormat.Culture),
                RightText = right.ToString(TextFormat.Culture),
                LeftColor = MemberColors.Find(members[0].Color).Main,
                RightColor = MemberColors.Find(members.Count > 1 ? members[1].Color : members[0].Color).Main,
                LeftShare = left + right == 0 ? 0.5 : (double)left / (left + right),
            });
        }

        HasCategories = Categories.Count > 0;
    }
}

public sealed record RankingPeriodViewModel(int Weeks, string Label, bool IsSelected);

public sealed record ChartSeries(string Name, string Color, IReadOnlyList<double> Values);

public sealed class CategoryShareViewModel
{
    public required string Name { get; init; }

    public required string Icon { get; init; }

    public required string Color { get; init; }

    public required string ColorLight { get; init; }

    public required string LeftText { get; init; }

    public required string RightText { get; init; }

    public required string LeftColor { get; init; }

    public required string RightColor { get; init; }

    public double LeftShare { get; init; }
}
