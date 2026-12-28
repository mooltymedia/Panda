using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Panda.Core.Household;

namespace Panda.Core.ViewModels;

public partial class ProfileDraftViewModel : ObservableObject
{
    public ProfileDraftViewModel(string id, string name, string colorKey)
    {
        Id = id;
        Name = name;
        Color = MemberColors.Find(colorKey);
        foreach (var color in MemberColors.All)
        {
            Colors.Add(new ColorChoiceViewModel(color) { IsSelected = color.Key == Color.Key });
        }
    }

    public event EventHandler? NameCommitted;

    public event EventHandler? ColorChosen;

    public event EventHandler? Activated;

    public string Id { get; }

    public ObservableCollection<ColorChoiceViewModel> Colors { get; } = [];

    public int MaxNameLength { get; } = MemberRepository.MaxNameLength;

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial MemberColor Color { get; set; }

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    [ObservableProperty]
    public partial bool CanActivate { get; set; } = true;

    public void MarkTaken(string? colorKey)
    {
        foreach (var choice in Colors)
        {
            choice.IsTaken = choice.Key == colorKey;
        }
    }

    [RelayCommand]
    private void ChooseColor(ColorChoiceViewModel? choice)
    {
        if (choice is null || choice.IsTaken || choice.IsSelected)
        {
            return;
        }

        foreach (var item in Colors)
        {
            item.IsSelected = ReferenceEquals(item, choice);
        }

        Color = choice.Color;
        ColorChosen?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void CommitName() => NameCommitted?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void Activate() => Activated?.Invoke(this, EventArgs.Empty);
}
