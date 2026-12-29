using Panda.Core.Catalog;
using Panda.Core.Household;
using Panda.Core.Localization;

namespace Panda.Tests.ViewModels;

[Collection(TestApp.Collection)]
public sealed class HouseholdViewModelTests
{
    [Fact]
    public async Task RefreshAsync_ListsEveryCategoryEvenTheHiddenOnes()
    {
        using var app = await TestApp.CreateAsync();

        await app.Settings.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal(11, app.Settings.Categories.Count);
        Assert.Equal(6, app.Settings.Categories.Count(category => category.IsVisible));
        Assert.Same(app.Settings.Categories[0], app.Settings.SelectedCategory);
        Assert.Equal(["Léa", "Tom"], app.Settings.Members.Select(member => member.Name));
        Assert.True(app.Settings.Members[0].IsActive);
        Assert.True(app.Settings.Members[0].Colors.Single(color => color.Key == MemberColors.Mandarin).IsTaken);
    }

    [Fact]
    public async Task ToggleVisibleCommand_OnACategory_ShowsItOnTheHomeScreen()
    {
        using var app = await TestApp.CreateAsync();
        await app.Settings.RefreshAsync(TestContext.Current.CancellationToken);
        var pets = app.Settings.Categories.Single(category => category.Id == "pets");

        await pets.ToggleVisibleCommand.ExecuteAsync(null);
        await app.Home.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.True(pets.IsVisible);
        Assert.Contains(app.Home.Categories, category => category.Id == "pets");
    }

    [Fact]
    public async Task ToggleVisibleCommand_OnAChore_HidesItFromTheHomeScreen()
    {
        using var app = await TestApp.CreateAsync();
        await app.Settings.RefreshAsync(TestContext.Current.CancellationToken);
        var chore = app.Settings.SelectedCategory!.Chores[0];

        await chore.ToggleVisibleCommand.ExecuteAsync(null);
        await app.Home.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.False(chore.IsVisible);
        Assert.DoesNotContain(app.Home.Categories[0].Chores, item => item.Id == chore.Id);
    }

    [Fact]
    public async Task IncreaseCommand_ChangesThePointsOfAChoreWithinTheScale()
    {
        using var app = await TestApp.CreateAsync();
        await app.Settings.RefreshAsync(TestContext.Current.CancellationToken);
        var chore = app.Settings.SelectedCategory!.Chores.Single(item => item.Id == "home.mopping");

        await chore.IncreaseCommand.ExecuteAsync(null);
        await chore.IncreaseCommand.ExecuteAsync(null);

        Assert.Equal(ChoreCatalog.MaxPoints, chore.Points);
        Assert.False(chore.IncreaseCommand.CanExecute(null));
        Assert.Equal(ChoreCatalog.MaxPoints, (await app.FindChoreAsync("home.mopping")).Points);

        await chore.DecreaseCommand.ExecuteAsync(null);

        Assert.Equal(ChoreCatalog.MaxPoints - 1, (await app.FindChoreAsync("home.mopping")).Points);
    }

    [Fact]
    public async Task AddChoreCommand_AddsAChoreToTheSelectedCategory()
    {
        using var app = await TestApp.CreateAsync();
        await app.Settings.RefreshAsync(TestContext.Current.CancellationToken);
        app.Settings.SelectCategoryCommand.Execute(app.Settings.Categories.Single(category => category.Id == "kitchen"));

        Assert.False(app.Settings.AddChoreCommand.CanExecute(null));

        app.Settings.NewChoreName = "Pain maison";
        app.Settings.IncreaseNewPointsCommand.Execute(null);
        await app.Settings.AddChoreCommand.ExecuteAsync(null);

        Assert.Equal("kitchen", app.Settings.SelectedCategory?.Id);
        var added = app.Settings.SelectedCategory!.Chores[^1];
        Assert.Equal("Pain maison", added.Name);
        Assert.Equal(4, added.Points);
        Assert.Equal(string.Empty, app.Settings.NewChoreName);
        Assert.Equal(3, app.Settings.NewChorePoints);
    }

    [Fact]
    public async Task CommitNameCommand_RenamesTheMember()
    {
        using var app = await TestApp.CreateAsync();
        await app.Settings.RefreshAsync(TestContext.Current.CancellationToken);
        var draft = app.Settings.Members[1];

        draft.Name = "  Thomas ";
        draft.CommitNameCommand.Execute(null);

        await TestApp.WaitForAsync(() => app.Session.Members[1].Name == "Thomas");
        Assert.Equal("Thomas", draft.Name);
        Assert.Equal(string.Empty, app.Settings.MemberError);
    }

    [Fact]
    public async Task CommitNameCommand_WithTheNameOfTheOtherMember_KeepsTheOldName()
    {
        using var app = await TestApp.CreateAsync();
        await app.Settings.RefreshAsync(TestContext.Current.CancellationToken);
        var draft = app.Settings.Members[1];

        draft.Name = "léa";
        draft.CommitNameCommand.Execute(null);

        Assert.Equal("Tom", draft.Name);
        Assert.Equal(Strings.Welcome_Error_SameName, app.Settings.MemberError);

        draft.Name = "   ";
        draft.CommitNameCommand.Execute(null);

        Assert.Equal("Tom", draft.Name);
        Assert.Equal(Strings.Household_Error_Name, app.Settings.MemberError);
    }

    [Fact]
    public async Task ChooseColorCommand_SavesAFreeColorAndIgnoresTheColorOfTheOtherMember()
    {
        using var app = await TestApp.CreateAsync();
        await app.Settings.RefreshAsync(TestContext.Current.CancellationToken);
        var draft = app.Settings.Members[0];

        draft.ChooseColorCommand.Execute(draft.Colors.Single(color => color.Key == MemberColors.Mandarin));

        Assert.Equal(MemberColors.Bamboo, draft.Color.Key);

        draft.ChooseColorCommand.Execute(draft.Colors.Single(color => color.Key == MemberColors.Lagoon));

        await TestApp.WaitForAsync(() => app.Session.Members[0].Color == MemberColors.Lagoon);
        Assert.True(app.Settings.Members[1].Colors.Single(color => color.Key == MemberColors.Lagoon).IsTaken);
        Assert.False(app.Settings.Members[1].Colors.Single(color => color.Key == MemberColors.Bamboo).IsTaken);
    }

    [Fact]
    public async Task WithoutSharing_NobodyCanChangeProfile()
    {
        using var app = await TestApp.CreateAsync();
        await app.Settings.RefreshAsync(TestContext.Current.CancellationToken);

        app.Settings.Members[1].ActivateCommand.Execute(null);

        Assert.True(app.Settings.IsMemberLocked);
        Assert.Equal(Strings.Household_Me_Alone, app.Settings.MemberHint);
        Assert.Equal(app.Lea.Id, app.Session.ActiveMemberId);
        Assert.Equal([true, false], app.Settings.Members.Select(member => member.IsActive));
        Assert.Equal([true, false], app.Settings.Members.Select(member => member.CanActivate));
    }
}
