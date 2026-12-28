using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Panda.Core.Household;

namespace Panda.Core.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly HouseholdSession _session;
    private bool _isNavigating;

    public MainViewModel(
        HouseholdSession session,
        AppPreferences preferences,
        HomeViewModel home,
        WeekViewModel week,
        RankingViewModel ranking,
        HouseholdViewModel household,
        WelcomeViewModel welcome,
        AboutViewModel about,
        SharingViewModel sharing,
        BackupViewModel backup)
    {
        ArgumentNullException.ThrowIfNull(welcome);
        ArgumentNullException.ThrowIfNull(sharing);
        ArgumentNullException.ThrowIfNull(backup);

        _session = session;
        Preferences = preferences;
        Home = home;
        Week = week;
        Ranking = ranking;
        Household = household;
        Welcome = welcome;
        About = about;
        Sharing = sharing;
        Backup = backup;
        Welcome.Completed += OnWelcomeCompleted;
        Sharing.HouseholdChanged += OnHouseholdChanged;
        Sharing.Left += OnSharingLeft;
        Household.WasReset += OnHouseholdReset;
        Backup.HouseholdRestored += OnHouseholdRestored;
    }

    public AppPreferences Preferences { get; }

    public HomeViewModel Home { get; }

    public WeekViewModel Week { get; }

    public RankingViewModel Ranking { get; }

    public HouseholdViewModel Household { get; }

    public WelcomeViewModel Welcome { get; }

    public AboutViewModel About { get; }

    public SharingViewModel Sharing { get; }

    public BackupViewModel Backup { get; }

    public bool IsConfirming =>
        Week.IsRemoveAsked || Backup.IsEraseAsked || Backup.IsReplaceAsked || Sharing.IsLeaveAsked || Household.IsResetAsked;

    [ObservableProperty]
    public partial AppScreen Screen { get; set; }

    [ObservableProperty]
    public partial bool IsSettingsVisible { get; set; }

    [ObservableProperty]
    public partial bool IsAboutVisible { get; set; }

    [ObservableProperty]
    public partial bool IsWelcomeVisible { get; set; }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _session.ReloadAsync(cancellationToken);

        if (_session.Members.Count == 0)
        {
            await Welcome.PrepareAsync(cancellationToken);
            IsWelcomeVisible = true;
            return;
        }

        IsWelcomeVisible = false;
        await RefreshAsync(cancellationToken);
    }

    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        var wasWelcomeVisible = IsWelcomeVisible;
        await _session.ReloadAsync(cancellationToken);

        if (_session.Members.Count == 0)
        {
            if (!wasWelcomeVisible)
            {
                await Welcome.StartOverAsync(cancellationToken);
                IsWelcomeVisible = true;
            }

            return;
        }

        if (wasWelcomeVisible)
        {
            Screen = AppScreen.Home;
        }

        await RefreshAsync(cancellationToken);
        IsWelcomeVisible = false;
    }

    public Task RefreshAsync(CancellationToken cancellationToken = default) => Screen switch
    {
        AppScreen.Week => Week.RefreshAsync(cancellationToken),
        AppScreen.Ranking => Ranking.RefreshAsync(cancellationToken),
        AppScreen.Household => Household.RefreshAsync(cancellationToken),
        _ => Home.RefreshAsync(cancellationToken),
    };

    [RelayCommand]
    private async Task NavigateAsync(AppScreen screen)
    {
        _isNavigating = true;
        try
        {
            Screen = screen;
        }
        finally
        {
            _isNavigating = false;
        }

        await RefreshAsync();
    }

    [RelayCommand]
    private void OpenSettings()
    {
        if (IsWelcomeVisible)
        {
            return;
        }

        CancelConfirmation();
        IsAboutVisible = false;
        IsSettingsVisible = true;
        _ = Backup.RefreshStatusAsync();
    }

    [RelayCommand]
    private void OpenAbout()
    {
        CancelConfirmation();
        IsSettingsVisible = false;
        IsAboutVisible = true;
    }

    [RelayCommand]
    private void ClosePanel()
    {
        if (IsConfirming)
        {
            CancelConfirmation();
            return;
        }

        IsSettingsVisible = false;
        IsAboutVisible = false;
        Sharing.CloseCommand.Execute(null);
    }

    private void CancelConfirmation()
    {
        Week.CancelRemoveCommand.Execute(null);
        Backup.CancelEraseCommand.Execute(null);
        Backup.CancelReplaceCommand.Execute(null);
        Sharing.CancelLeaveCommand.Execute(null);
        Household.CancelResetCommand.Execute(null);
    }

    partial void OnScreenChanged(AppScreen value)
    {
        if (!_isNavigating && !IsWelcomeVisible)
        {
            RefreshCurrentScreen();
        }
    }

    private async void RefreshCurrentScreen() => await RefreshAsync();

    private async void OnHouseholdRestored(object? sender, EventArgs e)
    {
        Sharing.Refresh();
        IsSettingsVisible = false;
        await ReopenAsync();
    }

    private void OnSharingLeft(object? sender, EventArgs e) => Household.AskResetAfterLeaving();

    private async void OnHouseholdReset(object? sender, EventArgs e) => await ReopenAsync();

    private Task ReopenAsync()
    {
        _isNavigating = true;
        Screen = AppScreen.Home;
        _isNavigating = false;
        return ReloadAsync();
    }

    private async void OnHouseholdChanged(object? sender, EventArgs e) => await ReloadAsync();

    private async void OnWelcomeCompleted(object? sender, EventArgs e)
    {
        Screen = AppScreen.Home;
        await Home.RefreshAsync();
        IsWelcomeVisible = false;
    }
}
