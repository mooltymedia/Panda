using CommunityToolkit.Mvvm.ComponentModel;
using Panda.Core.Household;

namespace Panda.Core.ViewModels;

public partial class PlayerViewModel : ObservableObject
{
    public PlayerViewModel(Member member)
    {
        ArgumentNullException.ThrowIfNull(member);

        var color = MemberColors.Find(member.Color);
        MemberId = member.Id;
        Name = member.Name;
        Main = color.Main;
        Light = color.Light;
        Dark = color.Dark;
    }

    public string MemberId { get; }

    public string Name { get; }

    public string Main { get; }

    public string Light { get; }

    public string Dark { get; }

    [ObservableProperty]
    public partial int Points { get; set; }

    [ObservableProperty]
    public partial string TodayText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    [ObservableProperty]
    public partial bool IsLeader { get; set; }

    [ObservableProperty]
    public partial PandaMood Mood { get; set; }
}
