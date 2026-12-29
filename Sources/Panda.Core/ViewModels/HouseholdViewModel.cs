using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Panda.Core.Catalog;
using Panda.Core.Chores;
using Panda.Core.Household;
using Panda.Core.Localization;

namespace Panda.Core.ViewModels;

public partial class HouseholdViewModel : ObservableObject
{
    private const int DefaultNewPoints = 3;

    private readonly HouseholdSession _session;
    private readonly IMemberRepository _members;
    private readonly IChoreRepository _chores;
    private readonly HouseholdReset _reset;
    private string? _selectedCategoryId;

    public HouseholdViewModel(HouseholdSession session, IMemberRepository members, IChoreRepository chores, SharingViewModel sharing, HouseholdReset reset)
    {
        Sharing = sharing;
        _session = session;
        _members = members;
        _chores = chores;
        _reset = reset;
        Sharing.MemberChosen += (_, _) => ShowActiveMember();
        Sharing.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SharingViewModel.IsLinked))
            {
                ShowActiveMember();
            }
        };
    }

    public event EventHandler? WasReset;

    public SharingViewModel Sharing { get; }

    public ObservableCollection<ProfileDraftViewModel> Members { get; } = [];

    public ObservableCollection<CategoryEditViewModel> Categories { get; } = [];

    public int MaxChoreNameLength { get; } = ChoreRepository.MaxNameLength;

    [ObservableProperty]
    public partial CategoryEditViewModel? SelectedCategory { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddChoreCommand))]
    public partial string NewChoreName { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(IncreaseNewPointsCommand))]
    [NotifyCanExecuteChangedFor(nameof(DecreaseNewPointsCommand))]
    public partial int NewChorePoints { get; set; } = DefaultNewPoints;

    [ObservableProperty]
    public partial string MemberError { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsMemberLocked { get; set; }

    [ObservableProperty]
    public partial string MemberHint { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsResetAsked { get; set; }

    [ObservableProperty]
    public partial string ResetTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ResetText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ResetCancelText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ResetError { get; set; } = string.Empty;

    private bool CanAddChore => SelectedCategory is not null && !string.IsNullOrWhiteSpace(NewChoreName);

    private bool CanIncreaseNewPoints => NewChorePoints < ChoreCatalog.MaxPoints;

    private bool CanDecreaseNewPoints => NewChorePoints > ChoreCatalog.MinPoints;

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _session.ReloadAsync(cancellationToken);
        LoadMembers();
        await LoadCategoriesAsync(cancellationToken);
    }

    public void AskResetAfterLeaving() => ShowReset(Strings.Reset_Left_Title, Strings.Reset_Left_Text, Strings.Reset_Keep);

    [RelayCommand]
    private void AskReset() => ShowReset(Strings.Reset_Title, Strings.Reset_Question, Strings.Common_Cancel);

    [RelayCommand]
    private void CancelReset() => IsResetAsked = false;

    [RelayCommand]
    private Task ErasePointsAsync() => ResetAsync(() => _reset.ErasePointsAsync());

    [RelayCommand]
    private Task EraseHouseholdAsync() => ResetAsync(() => _reset.EraseHouseholdAsync());

    private void ShowReset(string title, string text, string cancelText)
    {
        if (_session.IsShared)
        {
            return;
        }

        ResetTitle = title;
        ResetText = text;
        ResetCancelText = cancelText;
        ResetError = string.Empty;
        IsResetAsked = true;
    }

    private async Task ResetAsync(Func<Task> erase)
    {
        if (!IsResetAsked)
        {
            return;
        }

        ResetError = string.Empty;
        try
        {
            await Task.Run(erase);
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
            ResetError = Strings.Reset_Error;
            return;
        }

        IsResetAsked = false;
        WasReset?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void SelectCategory(CategoryEditViewModel? category)
    {
        foreach (var item in Categories)
        {
            item.IsSelected = ReferenceEquals(item, category);
        }

        SelectedCategory = category;
        _selectedCategoryId = category?.Id ?? _selectedCategoryId;
        AddChoreCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanAddChore))]
    private async Task AddChoreAsync()
    {
        if (SelectedCategory is null)
        {
            return;
        }

        await _chores.AddChoreAsync(SelectedCategory.Id, NewChoreName, NewChorePoints);
        NewChoreName = string.Empty;
        NewChorePoints = DefaultNewPoints;
        await LoadCategoriesAsync(CancellationToken.None);
    }

    [RelayCommand(CanExecute = nameof(CanIncreaseNewPoints))]
    private void IncreaseNewPoints() => NewChorePoints++;

    [RelayCommand(CanExecute = nameof(CanDecreaseNewPoints))]
    private void DecreaseNewPoints() => NewChorePoints--;

    private void LoadMembers()
    {
        Members.Clear();
        foreach (var member in _session.Players)
        {
            var draft = new ProfileDraftViewModel(member.Id, member.Name, member.Color);
            draft.NameCommitted += OnMemberChanged;
            draft.ColorChosen += OnMemberChanged;
            draft.Activated += OnMemberActivated;
            Members.Add(draft);
        }

        ShowActiveMember();
        MarkTakenColors();
    }

    private void MarkTakenColors()
    {
        foreach (var draft in Members)
        {
            draft.MarkTaken(Members.FirstOrDefault(other => !ReferenceEquals(other, draft))?.Color.Key);
        }
    }

    private async void OnMemberChanged(object? sender, EventArgs e)
    {
        if (sender is not ProfileDraftViewModel draft)
        {
            return;
        }

        var saved = _session.Members.FirstOrDefault(member => member.Id == draft.Id);
        if (saved is null)
        {
            return;
        }

        var name = draft.Name.Trim();
        var isTaken = Members.Any(other => !ReferenceEquals(other, draft)
            && string.Equals(other.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
        if (name.Length == 0 || name.Length > MemberRepository.MaxNameLength || isTaken)
        {
            MemberError = isTaken ? Strings.Welcome_Error_SameName : Strings.Household_Error_Name;
            draft.Name = saved.Name;
            return;
        }

        MemberError = string.Empty;
        if (name == saved.Name && draft.Color.Key == saved.Color)
        {
            return;
        }

        await _members.UpdateAsync(draft.Id, name, draft.Color.Key);
        await _session.ReloadAsync();
        draft.Name = name;
        MarkTakenColors();
    }

    private void OnMemberActivated(object? sender, EventArgs e)
    {
        if (sender is not ProfileDraftViewModel draft || _session.IsMemberLocked)
        {
            return;
        }

        _session.SetActive(draft.Id);
        ShowActiveMember();
    }

    private void ShowActiveMember()
    {
        IsMemberLocked = _session.IsMemberLocked;
        MemberHint = !IsMemberLocked ? string.Empty : _session.IsShared ? Strings.Household_Me_Locked : Strings.Household_Me_Alone;
        foreach (var draft in Members)
        {
            draft.IsActive = draft.Id == _session.ActiveMemberId;
            draft.CanActivate = draft.IsActive || !IsMemberLocked;
        }

        var order = _session.Players.Select(member => member.Id).ToList();
        for (var target = 0; target < order.Count; target++)
        {
            var current = Members.ToList().FindIndex(draft => draft.Id == order[target]);
            if (current > target)
            {
                Members.Move(current, target);
            }
        }
    }

    private async Task LoadCategoriesAsync(CancellationToken cancellationToken)
    {
        var categories = await _chores.GetCategoriesAsync(_session.Language, includeHidden: true, cancellationToken);

        Categories.Clear();
        foreach (var category in categories)
        {
            Categories.Add(new CategoryEditViewModel(category, _chores));
        }

        SelectCategory(Categories.FirstOrDefault(category => category.Id == _selectedCategoryId) ?? Categories.FirstOrDefault());
    }
}

public partial class CategoryEditViewModel : ObservableObject
{
    private readonly IChoreRepository _chores;

    public CategoryEditViewModel(Category category, IChoreRepository chores)
    {
        ArgumentNullException.ThrowIfNull(category);

        _chores = chores;
        Id = category.Id;
        Name = category.Name;
        Icon = category.Icon;
        Color = category.Color;
        ColorLight = category.ColorLight;
        IsVisible = !category.IsHidden;
        Chores = [.. category.Chores.Select(chore => new ChoreEditViewModel(chore, category, chores))];
        CountText = TextFormat.Chores(Chores.Count(chore => chore.IsVisible));
    }

    public string Id { get; }

    public string Name { get; }

    public string Icon { get; }

    public string Color { get; }

    public string ColorLight { get; }

    public string CountText { get; }

    public IReadOnlyList<ChoreEditViewModel> Chores { get; }

    [ObservableProperty]
    public partial bool IsVisible { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [RelayCommand]
    private async Task ToggleVisibleAsync()
    {
        var isVisible = !IsVisible;
        await _chores.SetCategoryHiddenAsync(Id, !isVisible);
        IsVisible = isVisible;
    }
}

public partial class ChoreEditViewModel : ObservableObject
{
    private readonly IChoreRepository _chores;

    public ChoreEditViewModel(Chore chore, Category category, IChoreRepository chores)
    {
        ArgumentNullException.ThrowIfNull(chore);
        ArgumentNullException.ThrowIfNull(category);

        _chores = chores;
        Id = chore.Id;
        Name = chore.Name;
        Color = category.Color;
        ColorLight = category.ColorLight;
        Points = chore.Points;
        IsVisible = !chore.IsHidden;
    }

    public string Id { get; }

    public string Name { get; }

    public string Color { get; }

    public string ColorLight { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(IncreaseCommand))]
    [NotifyCanExecuteChangedFor(nameof(DecreaseCommand))]
    public partial int Points { get; set; }

    [ObservableProperty]
    public partial bool IsVisible { get; set; }

    private bool CanIncrease => Points < ChoreCatalog.MaxPoints;

    private bool CanDecrease => Points > ChoreCatalog.MinPoints;

    [RelayCommand(CanExecute = nameof(CanIncrease))]
    private Task IncreaseAsync() => SetPointsAsync(Points + 1);

    [RelayCommand(CanExecute = nameof(CanDecrease))]
    private Task DecreaseAsync() => SetPointsAsync(Points - 1);

    [RelayCommand]
    private async Task ToggleVisibleAsync()
    {
        var isVisible = !IsVisible;
        await _chores.SetChoreHiddenAsync(Id, !isVisible);
        IsVisible = isVisible;
    }

    private async Task SetPointsAsync(int points)
    {
        await _chores.SetChorePointsAsync(Id, points);
        Points = points;
    }
}
