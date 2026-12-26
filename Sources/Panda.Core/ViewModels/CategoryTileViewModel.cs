using CommunityToolkit.Mvvm.ComponentModel;
using Panda.Core.Chores;
using Panda.Core.Localization;

namespace Panda.Core.ViewModels;

public partial class CategoryTileViewModel : ObservableObject
{
    public CategoryTileViewModel(Category category)
    {
        ArgumentNullException.ThrowIfNull(category);

        Id = category.Id;
        Name = category.Name;
        Icon = category.Icon;
        Color = category.Color;
        ColorLight = category.ColorLight;
        Chores = [.. category.Chores.Select(chore => new ChoreViewModel(chore, category))];
        CountText = TextFormat.Chores(Chores.Count);
    }

    public string Id { get; }

    public string Name { get; }

    public string Icon { get; }

    public string Color { get; }

    public string ColorLight { get; }

    public string CountText { get; }

    public IReadOnlyList<ChoreViewModel> Chores { get; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

public sealed class ChoreViewModel
{
    public ChoreViewModel(Chore chore, Category category)
    {
        ArgumentNullException.ThrowIfNull(chore);
        ArgumentNullException.ThrowIfNull(category);

        Id = chore.Id;
        Name = chore.Name;
        Points = chore.Points;
        PointsText = TextFormat.Gain(chore.Points);
        Color = category.Color;
        ColorLight = category.ColorLight;
    }

    public string Id { get; }

    public string Name { get; }

    public int Points { get; }

    public string PointsText { get; }

    public string Color { get; }

    public string ColorLight { get; }
}
