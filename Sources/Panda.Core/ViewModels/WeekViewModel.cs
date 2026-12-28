using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Panda.Core.Chores;
using Panda.Core.Household;
using Panda.Core.Localization;
using Panda.Core.Stats;
using Panda.Core.Ticks;
using Panda.Core.Weeks;

namespace Panda.Core.ViewModels;

public partial class WeekViewModel : ObservableObject
{
    private const string FormerMemberColor = "#9AA3B2";
    private const string FormerMemberLight = "#E3E7EE";

    private readonly HouseholdSession _session;
    private readonly IChoreRepository _chores;
    private readonly ITickService _ticks;
    private readonly IStatsService _stats;
    private readonly TimeProvider _timeProvider;
    private Week _week;
    private string? _memberId;
    private WeekTickViewModel? _removing;

    public WeekViewModel(
        HouseholdSession session,
        IChoreRepository chores,
        ITickService ticks,
        IStatsService stats,
        TimeProvider timeProvider)
    {
        _session = session;
        _chores = chores;
        _ticks = ticks;
        _stats = stats;
        _timeProvider = timeProvider;
        _week = CurrentWeek();
    }

    public ObservableCollection<WeekFilterViewModel> Filters { get; } = [];

    public ObservableCollection<WeekTotalViewModel> Totals { get; } = [];

    public ObservableCollection<WeekDayViewModel> Days { get; } = [];

    [ObservableProperty]
    public partial string Title { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Dates { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    public partial string EmptyText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NextCommand))]
    [NotifyCanExecuteChangedFor(nameof(ShowCurrentCommand))]
    public partial bool IsPast { get; set; }

    [ObservableProperty]
    public partial bool IsRemoveAsked { get; set; }

    [ObservableProperty]
    public partial string RemoveText { get; set; } = string.Empty;

    public Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        _week = CurrentWeek();
        _memberId = null;
        return LoadAsync(cancellationToken);
    }

    [RelayCommand]
    private Task PreviousAsync()
    {
        _week = _week.Previous;
        return LoadAsync(CancellationToken.None);
    }

    [RelayCommand(CanExecute = nameof(IsPast))]
    private Task NextAsync()
    {
        _week = _week.Next;
        return LoadAsync(CancellationToken.None);
    }

    [RelayCommand(CanExecute = nameof(IsPast))]
    private Task ShowCurrentAsync()
    {
        _week = CurrentWeek();
        return LoadAsync(CancellationToken.None);
    }

    [RelayCommand]
    private Task SelectFilterAsync(WeekFilterViewModel? filter)
    {
        _memberId = filter?.MemberId;
        return LoadAsync(CancellationToken.None);
    }

    [RelayCommand]
    private void AskRemove(WeekTickViewModel? tick)
    {
        if (tick is null || !CanRemove(tick.MemberId))
        {
            return;
        }

        _removing = tick;
        RemoveText = string.Join(" · ", tick.ChoreName, tick.PointsText, tick.MemberName);
        IsRemoveAsked = true;
    }

    [RelayCommand]
    private void CancelRemove()
    {
        _removing = null;
        IsRemoveAsked = false;
    }

    [RelayCommand]
    private async Task RemoveAsync()
    {
        var tick = _removing;
        CancelRemove();
        if (tick is null || !CanRemove(tick.MemberId))
        {
            return;
        }

        await _ticks.RemoveAsync(tick.Id);
        await LoadAsync(CancellationToken.None);
    }

    private bool CanRemove(string memberId) => !_session.IsShared || memberId == _session.ActiveMemberId;

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var current = CurrentWeek();
        if (_week.Start > current.Start)
        {
            _week = current;
        }

        IsPast = _week.Start < current.Start;
        Title = _week == current
            ? Strings.Week_Title_Current
            : _week == current.Previous ? Strings.Week_Title_Previous : Strings.Week_Title_Past;
        Dates = TextFormat.WeekRange(_week);
        EmptyText = IsPast ? Strings.Week_Empty_Past : Strings.Week_Empty_Current;

        var members = _session.Players;
        if (members.All(member => member.Id != _memberId))
        {
            _memberId = null;
        }

        Filters.Clear();
        Filters.Add(new WeekFilterViewModel(null, Strings.Week_Filter_All, FormerMemberColor, _memberId is null));
        foreach (var member in members)
        {
            Filters.Add(new WeekFilterViewModel(member.Id, member.Name, MemberColors.Find(member.Color).Main, member.Id == _memberId));
        }

        var points = (await _stats.GetWeeklySeriesAsync(_week, 1, cancellationToken))[0];
        Totals.Clear();
        foreach (var member in members)
        {
            var color = MemberColors.Find(member.Color);
            Totals.Add(new WeekTotalViewModel(member.Name, color.Main, color.Light, TextFormat.Points(points.For(member.Id))));
        }

        var categories = (await _chores.GetCategoriesAsync(_session.Language, includeHidden: true, cancellationToken))
            .ToDictionary(category => category.Id, StringComparer.Ordinal);
        var entries = await _ticks.GetWeekAsync(_week, _session.Language, _memberId, cancellationToken);

        Days.Clear();
        foreach (var day in entries.GroupBy(entry => entry.DoneOn).OrderByDescending(group => group.Key))
        {
            Days.Add(new WeekDayViewModel(
                TextFormat.LongDay(day.Key),
                TextFormat.Points(day.Sum(entry => entry.Points)),
                [.. day.Select(entry => CreateTick(entry, categories, members))]));
        }

        IsEmpty = Days.Count == 0;
    }

    private WeekTickViewModel CreateTick(TickEntry entry, Dictionary<string, Category> categories, IReadOnlyList<Member> members)
    {
        var member = members.FirstOrDefault(item => item.Id == entry.MemberId);
        var memberColor = member is null ? null : MemberColors.Find(member.Color);
        categories.TryGetValue(entry.CategoryId, out var category);

        return new WeekTickViewModel
        {
            Id = entry.Id,
            MemberId = entry.MemberId,
            CanRemove = CanRemove(entry.MemberId),
            ChoreName = entry.ChoreName,
            Icon = category?.Icon ?? string.Empty,
            Color = entry.Color,
            ColorLight = category?.ColorLight ?? entry.Color,
            MemberName = member?.Name ?? Strings.Week_FormerMember,
            MemberColor = memberColor?.Main ?? FormerMemberColor,
            MemberLight = memberColor?.Light ?? FormerMemberLight,
            PointsText = TextFormat.Gain(entry.Points),
            Time = TextFormat.Time(TimeZoneInfo.ConvertTime(entry.DoneAt, _timeProvider.LocalTimeZone)),
            Comment = entry.Comment ?? string.Empty,
        };
    }

    private Week CurrentWeek() => Week.Of(DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime));
}

public sealed record WeekFilterViewModel(string? MemberId, string Name, string Color, bool IsSelected);

public sealed record WeekTotalViewModel(string Name, string Color, string ColorLight, string PointsText);

public sealed record WeekDayViewModel(string Title, string PointsText, IReadOnlyList<WeekTickViewModel> Ticks);

public sealed class WeekTickViewModel
{
    public required string Id { get; init; }

    public required string MemberId { get; init; }

    public required bool CanRemove { get; init; }

    public required string ChoreName { get; init; }

    public required string Icon { get; init; }

    public required string Color { get; init; }

    public required string ColorLight { get; init; }

    public required string MemberName { get; init; }

    public required string MemberColor { get; init; }

    public required string MemberLight { get; init; }

    public required string PointsText { get; init; }

    public required string Time { get; init; }

    public required string Comment { get; init; }

    public bool HasComment => Comment.Length > 0;
}
