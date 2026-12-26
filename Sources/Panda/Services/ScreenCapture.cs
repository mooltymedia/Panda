using System.Diagnostics;
using System.IO;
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

            await main.NavigateCommand.ExecuteAsync(AppScreen.Ranking);
            await SaveAsync(window, directory, "Classement", theme);

            await main.NavigateCommand.ExecuteAsync(AppScreen.Household);
            await SaveAsync(window, directory, "Foyer", theme);

            main.OpenSettingsCommand.Execute(null);
            await SaveAsync(window, directory, "Réglages", theme);

            main.OpenAboutCommand.Execute(null);
            await SaveAsync(window, directory, "À propos", theme);
            main.ClosePanelCommand.Execute(null);
        }
    }

    private static Task SaveAsync(MainWindow window, string directory, string screen, string theme) =>
        window.SaveCaptureAsync(Path.Combine(directory, $"{screen} - {theme}.png"));
}
