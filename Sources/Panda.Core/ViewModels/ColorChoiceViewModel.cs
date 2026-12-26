using CommunityToolkit.Mvvm.ComponentModel;
using Panda.Core.Household;

namespace Panda.Core.ViewModels;

public partial class ColorChoiceViewModel(MemberColor color) : ObservableObject
{
    public MemberColor Color { get; } = color;

    public string Key => Color.Key;

    public string Main => Color.Main;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    public partial bool IsTaken { get; set; }
}
