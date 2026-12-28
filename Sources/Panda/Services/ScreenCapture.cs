using System.Diagnostics;
using System.IO;
using Panda.Core.Localization;
using Panda.Core.ViewModels;

namespace Panda.Services;

public static class ScreenCapture
{
    public const string BindingLogFileName = "liaisons.log";

    public static void TraceBindings(string directory)
    {
        Directory.CreateDirectory(directory);
        var listener = new TextWriterTraceListener(Path.Combine(directory, BindingLogFileName));
        PresentationTraceSources.Refresh();
        PresentationTraceSources.DataBindingSource.Listeners.Add(listener);
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
        Trace.AutoFlush = true;
    }

    public static async Task RunAsync(MainWindow window, MainViewModel main, string directory)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(main);

        Directory.CreateDirectory(directory);

        foreach (var isDark in new[] { false, true })
        {
            main.Preferences.IsDarkTheme = isDark;
            var theme = isDark ? "sombre" : "clair";

            if (main.IsWelcomeVisible)
            {
                await SaveAsync(window, directory, "Bienvenue", theme);
                continue;
            }

            await main.NavigateCommand.ExecuteAsync(AppScreen.Home);
            if (main.Home.IsCelebrationVisible)
            {
                await SaveAsync(window, directory, "Cérémonie", theme);
                main.Home.DismissCelebrationCommand.Execute(null);
            }

            await SaveAsync(window, directory, "Accueil", theme);

            if (main.Home.SelectedCategory is { Chores.Count: > 0 } category)
            {
                await main.Home.TickCommand.ExecuteAsync(category.Chores[0]);
                await SaveAsync(window, directory, "Accueil - annonce", theme);
                await main.Home.UndoCommand.ExecuteAsync(null);
            }

            await main.NavigateCommand.ExecuteAsync(AppScreen.Week);
            await SaveAsync(window, directory, "Semaine", theme);
            if (main.Week.Days is [{ Ticks: [var tick, ..] }, ..])
            {
                main.Week.AskRemoveCommand.Execute(tick);
                await SaveAsync(window, directory, "Semaine - suppression", theme);
                main.ClosePanelCommand.Execute(null);
            }

            await main.NavigateCommand.ExecuteAsync(AppScreen.Ranking);
            await SaveAsync(window, directory, "Classement", theme);

            await main.NavigateCommand.ExecuteAsync(AppScreen.Household);
            await SaveAsync(window, directory, "Foyer", theme);
            main.Household.AskResetCommand.Execute(null);
            await SaveAsync(window, directory, "Foyer - repartir de zéro", theme);
            main.ClosePanelCommand.Execute(null);

            if (main.Sharing.IsAvailable)
            {
                await SaveSharingAsync(window, main, directory, theme);
            }

            main.OpenSettingsCommand.Execute(null);
            await SaveAsync(window, directory, "Réglages", theme);

            main.Backup.EraseText = Strings.Backup_Erase;
            main.Backup.EraseWarning = Strings.Backup_Erase_Confirm;
            main.Backup.IsEraseAsked = true;
            await SaveAsync(window, directory, "Réglages - effacer la copie", theme);
            main.ClosePanelCommand.Execute(null);

            main.OpenAboutCommand.Execute(null);
            await SaveAsync(window, directory, "À propos", theme);
            main.ClosePanelCommand.Execute(null);
        }
    }

    private static async Task SaveSharingAsync(MainWindow window, MainViewModel main, string directory, string theme)
    {
        var sharing = main.Sharing;

        sharing.InviteCode = "K7PM-2XQ9";
        sharing.InviteMessage = Strings.Invite_Waiting;
        sharing.InviteHint = TextFormat.Fill(Strings.Invite_Expires_Format, TextFormat.Time(new DateTimeOffset(2026, 12, 26, 18, 45, 0, TimeSpan.Zero)));
        sharing.IsInviteVisible = true;
        await SaveAsync(window, directory, "Invitation", theme);
        sharing.CloseCommand.Execute(null);

        sharing.JoinCode = "K7PM-2X";
        sharing.WillReplace = true;
        sharing.IsJoinVisible = true;
        await SaveAsync(window, directory, "Rejoindre", theme);
        sharing.CloseCommand.Execute(null);

        sharing.Profiles.Clear();
        foreach (var player in new[] { main.Home.Left, main.Home.Right })
        {
            if (player is not null)
            {
                sharing.Profiles.Add(player);
            }
        }

        sharing.IsWhoVisible = true;
        await SaveAsync(window, directory, "Qui es-tu", theme);
        sharing.CloseCommand.Execute(null);

        sharing.AskLeaveCommand.Execute(null);
        await SaveAsync(window, directory, "Quitter le partage", theme);
        main.ClosePanelCommand.Execute(null);
    }

    private static Task SaveAsync(MainWindow window, string directory, string screen, string theme) =>
        window.SaveCaptureAsync(Path.Combine(directory, $"{screen} - {theme}.png"));
}
