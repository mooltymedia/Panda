using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Panda.Core.Chores;
using Panda.Core.Configuration;
using Panda.Core.Household;
using Panda.Core.Localization;
using Panda.Core.Sounds;
using Panda.Core.Stats;
using Panda.Core.Ticks;
using Panda.Core.Weeks;

namespace Panda.Core.ViewModels;

public partial class HomeViewModel : ObservableObject, IDisposable
{
    private const int MotivationGap = 10;
    private const int BigTickPoints = 5;

    private static readonly TimeSpan ToastDuration = TimeSpan.FromSeconds(7);

    private readonly HouseholdSession _session;
    private readonly IChoreRepository _chores;
    private readonly ITickService _ticks;
    private readonly IStatsService _stats;
    private readonly IPandaSettingsStore _store;
    private readonly ISoundPlayer _sounds;
    private readonly TimeProvider _timeProvider;
    private CancellationTokenSource? _toastTimer;
    private string? _lastTickId;
    private string? _selectedCategoryId;
    private string? _celebrationKey;

    public HomeViewModel(
        HouseholdSession session,
        IChoreRepository chores,
        ITickService ticks,
        IStatsService stats,
        IPandaSettingsStore store,
        ISoundPlayer sounds,
        TimeProvider timeProvider)
    {
        _session = session;
        _chores = chores;
        _ticks = ticks;
        _stats = stats;
        _store = store;
        _sounds = sounds;
        _timeProvider = timeProvider;
    }

    public event EventHandler<TickedEventArgs>? Ticked;

    public ObservableCollection<CategoryTileViewModel> Categories { get; } = [];

    [ObservableProperty]
    public partial PlayerViewModel? Left { get; set; }

    [ObservableProperty]
    public partial PlayerViewModel? Right { get; set; }

    [ObservableProperty]
    public partial CategoryTileViewModel? SelectedCategory { get; set; }

    [ObservableProperty]
    public partial string Dates { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Standing { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Hint { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string TouchHint { get; set; } = string.Empty;

    [ObservableProperty]
    public partial double LeftShare { get; set; } = 0.5;

    [ObservableProperty]
    public partial bool IsToastVisible { get; set; }

    [ObservableProperty]
    public partial string ToastTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ToastDetail { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsCelebrationVisible { get; set; }

    [ObservableProperty]
    public partial string CelebrationTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CelebrationScore { get; set; } = string.Empty;

    [ObservableProperty]
    public partial PlayerViewModel? Champion { get; set; }

    private IEnumerable<PlayerViewModel> Players =>
        new[] { Left, Right }.Where(player => player is not null).Select(player => player!);

    private PlayerViewModel? ActivePlayer => Players.FirstOrDefault(player => player.MemberId == _session.ActiveMemberId);

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        var week = Week.Of(Today());
        Dates = TextFormat.WeekRange(week);

        var members = _session.Members;
        Left = members.Count > 0 ? new PlayerViewModel(members[0]) : null;
        Right = members.Count > 1 ? new PlayerViewModel(members[1]) : null;

        var categories = await _chores.GetCategoriesAsync(_session.Language, cancellationToken: cancellationToken);
        Categories.Clear();
        foreach (var category in categories.Where(category => category.Chores.Count > 0))
        {
            Categories.Add(new CategoryTileViewModel(category));
        }

        SelectCategory(Categories.FirstOrDefault(category => category.Id == _selectedCategoryId) ?? Categories.FirstOrDefault());

        await UpdateScoresAsync(cancellationToken);
        await PrepareCelebrationAsync(week, cancellationToken);
    }

    public async Task TickWithCommentAsync(ChoreViewModel? chore, string? comment, CancellationToken cancellationToken = default)
    {
        var active = ActivePlayer;
        if (chore is null || active is null)
        {
            return;
        }

        var leaderBefore = Players.FirstOrDefault(player => player.IsLeader)?.MemberId;
        var tick = await _ticks.AddAsync(active.MemberId, chore.Id, comment, cancellationToken);
        _lastTickId = tick.Id;

        var leaderAfter = await UpdateScoresAsync(cancellationToken);
        var leadChanged = leaderAfter == active.MemberId && leaderAfter != leaderBefore;

        ShowToast(chore.Name, TextFormat.Fill(Strings.Home_Toast_Format, tick.Points, active.Name));
        _sounds.Play(leadChanged ? SoundEffect.Lead : tick.Points >= BigTickPoints ? SoundEffect.BigTick : SoundEffect.Tick);
        Ticked?.Invoke(this, new TickedEventArgs(active.MemberId, chore.Id, tick.Points, leadChanged));
    }

    public void Dispose()
    {
        CancelToastTimer();
        GC.SuppressFinalize(this);
    }

    [RelayCommand]
    private Task TickAsync(ChoreViewModel? chore) => TickWithCommentAsync(chore, null);

    [RelayCommand]
    private async Task UndoAsync()
    {
        var tickId = _lastTickId;
        _lastTickId = null;
        CancelToastTimer();
        IsToastVisible = false;

        if (tickId is not null && await _ticks.RemoveAsync(tickId))
        {
            await UpdateScoresAsync(CancellationToken.None);
            _sounds.Play(SoundEffect.Undo);
        }
    }

    [RelayCommand]
    private void SelectCategory(CategoryTileViewModel? category)
    {
        foreach (var tile in Categories)
        {
            tile.IsSelected = ReferenceEquals(tile, category);
        }

        SelectedCategory = category;
        _selectedCategoryId = category?.Id ?? _selectedCategoryId;
    }

    [RelayCommand]
    private void SelectPlayer(PlayerViewModel? player)
    {
        if (player is null)
        {
            return;
        }

        _session.SetActive(player.MemberId);
        ApplyActivePlayer();
    }

    [RelayCommand]
    private void DismissCelebration()
    {
        IsCelebrationVisible = false;
        if (_celebrationKey is not null)
        {
            _store.Settings.CelebratedWeek = _celebrationKey;
            _store.Save();
        }
    }

    private async Task<string?> UpdateScoresAsync(CancellationToken cancellationToken)
    {
        var today = Today();
        var scores = await _stats.GetWeekScoresAsync(Week.Of(today), today, cancellationToken);
        var standing = WeekStanding.From(scores);

        foreach (var player in Players)
        {
            var score = scores.FirstOrDefault(item => item.MemberId == player.MemberId);
            player.Points = score?.Points ?? 0;
            player.TodayText = TextFormat.Fill(Strings.Home_Today_Format, score?.TodayPoints ?? 0);
            player.IsLeader = player.MemberId == standing.LeaderId;
            player.Mood = player.IsLeader
                ? PandaMood.Delighted
                : standing.LeaderId is not null && standing.Gap >= MotivationGap ? PandaMood.Motivated : PandaMood.Happy;
        }

        var left = Left?.Points ?? 0;
        var right = Right?.Points ?? 0;
        LeftShare = left + right == 0 ? 0.5 : (double)left / (left + right);
        Standing = DescribeStanding(standing, left + right);
        ApplyActivePlayer();

        return standing.LeaderId;
    }

    private string DescribeStanding(WeekStanding standing, int total)
    {
        var leader = Players.FirstOrDefault(player => player.MemberId == standing.LeaderId);
        if (leader is null)
        {
            return total == 0 ? Strings.Home_Standing_Start : Strings.Home_Standing_Tie;
        }

        var template = TextFormat.IsSingular(standing.Gap) ? Strings.Home_Standing_Lead_One : Strings.Home_Standing_Lead_Other;
        return TextFormat.Fill(template, leader.Name, standing.Gap);
    }

    private void ApplyActivePlayer()
    {
        foreach (var player in Players)
        {
            player.IsActive = player.MemberId == _session.ActiveMemberId;
        }

        var active = ActivePlayer;
        Hint = active is null ? string.Empty : TextFormat.Fill(Strings.Home_Hint_Format, active.Name);
        TouchHint = active is null ? string.Empty : TextFormat.Fill(Strings.Home_Hint_Touch_Format, active.Name);
    }

    private async Task PrepareCelebrationAsync(Week week, CancellationToken cancellationToken)
    {
        var previous = week.Previous;
        var key = previous.Start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (IsCelebrationVisible || _session.Members.Count < 2 || _store.Settings.CelebratedWeek == key)
        {
            return;
        }

        var points = (await _stats.GetWeeklySeriesAsync(previous, 1, cancellationToken))[0];
        var standing = WeekStanding.From(points.Points);
        var champion = _session.Members.FirstOrDefault(member => member.Id == standing.LeaderId);
        if (champion is null)
        {
            return;
        }

        var championPoints = points.For(champion.Id);
        Champion = new PlayerViewModel(champion) { IsLeader = true, Mood = PandaMood.Delighted, Points = championPoints };
        CelebrationTitle = TextFormat.Fill(Strings.Celebration_Title_Format, champion.Name);
        CelebrationScore = TextFormat.Fill(Strings.Celebration_Score_Format, championPoints, championPoints - standing.Gap);
        _celebrationKey = key;
        IsCelebrationVisible = true;
        _sounds.Play(SoundEffect.Celebration);
    }

    private void ShowToast(string title, string detail)
    {
        CancelToastTimer();
        _toastTimer = new CancellationTokenSource();
        ToastTitle = title;
        ToastDetail = detail;
        IsToastVisible = true;
        _ = HideToastLaterAsync(_toastTimer.Token);
    }

    private async Task HideToastLaterAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(ToastDuration, _timeProvider, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        IsToastVisible = false;
        _lastTickId = null;
    }

    private void CancelToastTimer()
    {
        _toastTimer?.Cancel();
        _toastTimer?.Dispose();
        _toastTimer = null;
    }

    private DateOnly Today() => DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
}
