using System.ComponentModel;
using Panda.Core.Localization;
using Panda.Core.Ticks;
using Panda.Core.ViewModels;
using Panda.Mobile.Controls;
using Panda.Mobile.Services;
using Panda.Mobile.Themes;

namespace Panda.Mobile.Pages;

public partial class MainPage : ContentPage
{
    private const int RainLeaves = 70;
    private const double SettingsFadeDistance = 28;
    private const int LanguageColumns = 2;

    private readonly MainViewModel _main;
    private readonly IQrScanner? _scanner;
    private readonly Dictionary<AppScreen, ScrollView> _scrolls = [];
    private ChoreViewModel? _commentChore;

    public MainPage(MainViewModel main, IQrScanner? scanner)
    {
        ArgumentNullException.ThrowIfNull(main);

        _main = main;
        _scanner = scanner;
        InitializeComponent();
        BindingContext = main;
        ScanButton.IsVisible = scanner is not null;
        if (scanner is not null)
        {
            JoinIntro.Text = Strings.Join_Intro_Scan;
        }

        CommentBox.MaxLength = TickService.MaxCommentLength;
        JoinBox.Keyboard = Keyboard.Create(KeyboardFlags.CapitalizeCharacter);
        BuildLanguages();

        main.PropertyChanged += OnMainChanged;
        main.Home.PropertyChanged += OnHomeChanged;
        HomeScreen.CommentRequested += OnCommentRequested;
        Track(AppScreen.Home, HomeScreen);
        Track(AppScreen.Week, WeekScreen);
        Track(AppScreen.Ranking, RankingScreen);
        Track(AppScreen.Household, HouseholdScreen);
        ShowScreen();
        Loaded += OnLoaded;
    }

    public void Detach()
    {
        _main.PropertyChanged -= OnMainChanged;
        _main.Home.PropertyChanged -= OnHomeChanged;
        HomeScreen.CommentRequested -= OnCommentRequested;
        HomeScreen.Detach();

        foreach (var scroll in _scrolls.Values)
        {
            scroll.Scrolled -= OnScreenScrolled;
        }
    }

    protected override bool OnBackButtonPressed()
    {
        if (CommentSheet.IsOpen)
        {
            CloseComment();
        }
        else if (_main.Home.IsCelebrationVisible)
        {
            _main.Home.DismissCelebrationCommand.Execute(null);
        }
        else if (_main.IsSettingsVisible || _main.IsAboutVisible || _main.Sharing.IsPanelOpen)
        {
            _main.ClosePanelCommand.Execute(null);
        }
        else if (_main.IsWelcomeVisible)
        {
            return base.OnBackButtonPressed();
        }
        else if (_main.Screen != AppScreen.Home)
        {
            Navigate(AppScreen.Home);
        }
        else if (!HomeScreen.ShowCategories())
        {
            return base.OnBackButtonPressed();
        }

        return true;
    }

    private static void Mark(Glyph icon, Label label, bool isSelected)
    {
        var color = isSelected ? Palette.Selected : Palette.Muted;
        icon.SetDynamicResource(Glyph.StrokeProperty, color);
        label.SetDynamicResource(Label.TextColorProperty, color);
    }

    private void Track(AppScreen screen, IVisualTreeElement view)
    {
        var scroll = view.GetVisualTreeDescendants().OfType<ScrollView>().First(candidate => candidate.Orientation == ScrollOrientation.Vertical);
        _scrolls[screen] = scroll;
        scroll.Scrolled += OnScreenScrolled;
    }

    private void OnScreenScrolled(object? sender, ScrolledEventArgs e) => PlaceSettingsButton();

    private void PlaceSettingsButton()
    {
        var offset = _scrolls.TryGetValue(_main.Screen, out var scroll) ? scroll.ScrollY : 0;
        var opacity = Math.Clamp(1 - (offset / SettingsFadeDistance), 0, 1);
        SettingsButton.Opacity = opacity;
        SettingsButton.InputTransparent = opacity < 0.5;
    }

    private void OnLoaded(object? sender, EventArgs e)
    {
        if (_main.Home.IsCelebrationVisible)
        {
            Celebrate();
        }
    }

    private void OnMainChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Screen))
        {
            ShowScreen();
        }
    }

    private void OnHomeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HomeViewModel.IsCelebrationVisible) && _main.Home.IsCelebrationVisible)
        {
            Celebrate();
        }
    }

    private void Celebrate()
    {
        if (Motion.IsEnabled)
        {
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(250), () => CelebrationLeaves.Rain(RainLeaves));
        }
    }

    private void ShowScreen()
    {
        var screen = _main.Screen;
        HomeScreen.IsVisible = screen == AppScreen.Home;
        WeekScreen.IsVisible = screen == AppScreen.Week;
        RankingScreen.IsVisible = screen == AppScreen.Ranking;
        HouseholdScreen.IsVisible = screen == AppScreen.Household;

        Mark(HomeTabIcon, HomeTabLabel, screen == AppScreen.Home);
        Mark(WeekTabIcon, WeekTabLabel, screen == AppScreen.Week);
        Mark(RankingTabIcon, RankingTabLabel, screen == AppScreen.Ranking);
        Mark(HouseholdTabIcon, HouseholdTabLabel, screen == AppScreen.Household);
        PlaceSettingsButton();
    }

    private void BuildLanguages()
    {
        foreach (var language in _main.Preferences.Languages)
        {
            var isCurrent = language == _main.Preferences.Language;
            var name = new Label
            {
                Text = language.Name,
                FontSize = 15,
                FontAttributes = FontAttributes.Bold,
                VerticalOptions = LayoutOptions.Center,
                VerticalTextAlignment = TextAlignment.Center,
            };
            var content = new Grid
            {
                ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)],
                ColumnSpacing = 12,
                Children = { new FlagView(language.Code), name },
            };
            Grid.SetColumn(name, 1);
            var chip = new Border
            {
                StrokeThickness = 0,
                StrokeShape = Palette.Rounded(16),
                Padding = new Thickness(14, 0),
                HeightRequest = 48,
                Content = content,
            };

            if (isCurrent)
            {
                chip.BackgroundColor = Palette.Accent;
                name.TextColor = Colors.White;
            }
            else
            {
                chip.SetDynamicResource(BackgroundColorProperty, Palette.Chip);
            }

            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) => _main.Preferences.Language = language;
            chip.GestureRecognizers.Add(tap);
            var index = LanguageChips.Children.Count;
            if (index % LanguageColumns == 0)
            {
                LanguageChips.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }

            LanguageChips.Add(chip, index % LanguageColumns, index / LanguageColumns);
        }
    }

    private void OnHomeTabTapped(object? sender, TappedEventArgs e)
    {
        if (_main.Screen == AppScreen.Home)
        {
            HomeScreen.ShowCategories();
        }
        else
        {
            Navigate(AppScreen.Home);
        }
    }

    private void OnWeekTabTapped(object? sender, TappedEventArgs e) => Navigate(AppScreen.Week);

    private void OnRankingTabTapped(object? sender, TappedEventArgs e) => Navigate(AppScreen.Ranking);

    private void OnHouseholdTabTapped(object? sender, TappedEventArgs e) => Navigate(AppScreen.Household);

    private void Navigate(AppScreen screen) => _main.NavigateCommand.Execute(screen);

    private void OnProfileChosen(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: PlayerViewModel profile })
        {
            _main.Sharing.ChooseCommand.Execute(profile);
        }
    }

    private async void OnScanClicked(object? sender, EventArgs e)
    {
        if (_scanner is null || _main.Sharing.IsJoining)
        {
            return;
        }

        JoinBox.Unfocus();
        ScanButton.IsEnabled = false;
        ScanButton.Text = Strings.Join_Scan_Preparing;

        try
        {
            var scan = await _scanner.ScanAsync();
            if (scan.Outcome == QrScanOutcome.Read)
            {
                await _main.Sharing.AcceptScanAsync(scan.Text);
            }
            else if (scan.Outcome == QrScanOutcome.Unavailable)
            {
                _main.Sharing.ReportScanUnavailable();
            }
        }
        finally
        {
            ScanButton.Text = Strings.Join_Scan;
            ScanButton.IsEnabled = true;
        }
    }

    private void OnCommentRequested(object? sender, ChoreViewModel chore)
    {
        _commentChore = chore;
        HomeScreen.IsCommenting = true;
        CommentChore.Text = $"{chore.Name}  ·  {chore.PointsText}";
        CommentBox.Text = string.Empty;
        CommentSheet.IsOpen = true;
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(260), () => CommentBox.Focus());
    }

    private async void OnCommentConfirmed(object? sender, EventArgs e)
    {
        var chore = _commentChore;
        var comment = CommentBox.Text?.Trim() ?? string.Empty;
        CloseComment();

        if (chore is not null)
        {
            await _main.Home.TickWithCommentAsync(chore, comment.Length == 0 ? null : comment);
        }
    }

    private void OnCommentCancelled(object? sender, EventArgs e) => CloseComment();

    private void OnCommentDismissed(object? sender, EventArgs e) => CloseComment();

    private void CloseComment()
    {
        _commentChore = null;
        CommentBox.Unfocus();
        CommentSheet.IsOpen = false;
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(350), () => HomeScreen.IsCommenting = false);
    }
}
