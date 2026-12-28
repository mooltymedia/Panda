using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Panda.Core.Chores;
using Panda.Core.Household;
using Panda.Core.Localization;

namespace Panda.Core.ViewModels;

public partial class WelcomeViewModel : ObservableObject
{
    private readonly HouseholdSession _session;
    private readonly IMemberRepository _members;
    private readonly IChoreRepository _chores;

    public WelcomeViewModel(HouseholdSession session, IMemberRepository members, IChoreRepository chores, SharingViewModel sharing, BackupViewModel backup)
    {
        Sharing = sharing;
        Backup = backup;
        _session = session;
        _members = members;
        _chores = chores;

        First = new ProfileDraftViewModel(string.Empty, string.Empty, MemberColors.Bamboo);
        Second = new ProfileDraftViewModel(string.Empty, string.Empty, MemberColors.Mandarin);
        First.PropertyChanged += (_, _) => Synchronize();
        Second.PropertyChanged += (_, _) => Synchronize();
        Synchronize();
    }

    public event EventHandler? Completed;

    public SharingViewModel Sharing { get; }

    public BackupViewModel Backup { get; }

    public ProfileDraftViewModel First { get; }

    public ProfileDraftViewModel Second { get; }

    public ObservableCollection<OptionalCategoryViewModel> OptionalCategories { get; } = [];

    [ObservableProperty]
    public partial string Error { get; set; } = string.Empty;

    private bool CanStart => !string.IsNullOrWhiteSpace(First.Name) && !string.IsNullOrWhiteSpace(Second.Name);

    public async Task PrepareAsync(CancellationToken cancellationToken = default)
    {
        var categories = await _chores.GetCategoriesAsync(_session.Language, includeHidden: true, cancellationToken);

        OptionalCategories.Clear();
        foreach (var category in categories.Where(category => category.IsOptional))
        {
            OptionalCategories.Add(new OptionalCategoryViewModel(category));
        }

        await Backup.RefreshOfferAsync();
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        if (string.Equals(First.Name.Trim(), Second.Name.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            Error = Strings.Welcome_Error_SameName;
            return;
        }

        Error = string.Empty;
        var first = await _members.AddAsync(First.Name, First.Color.Key);
        await _members.AddAsync(Second.Name, Second.Color.Key);

        foreach (var category in OptionalCategories)
        {
            await _chores.SetCategoryHiddenAsync(category.Id, !category.IsSelected);
        }

        await _session.ReloadAsync();
        _session.SetActive(first.Id);
        Completed?.Invoke(this, EventArgs.Empty);
    }

    private void Synchronize()
    {
        First.MarkTaken(Second.Color.Key);
        Second.MarkTaken(First.Color.Key);
        StartCommand.NotifyCanExecuteChanged();
    }
}

public partial class OptionalCategoryViewModel : ObservableObject
{
    public OptionalCategoryViewModel(Category category)
    {
        ArgumentNullException.ThrowIfNull(category);

        Id = category.Id;
        Name = category.Name;
        Icon = category.Icon;
        Color = category.Color;
        ColorLight = category.ColorLight;
        IsSelected = !category.IsHidden;
    }

    public string Id { get; }

    public string Name { get; }

    public string Icon { get; }

    public string Color { get; }

    public string ColorLight { get; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [RelayCommand]
    private void Toggle() => IsSelected = !IsSelected;
}
