using System.Globalization;
using System.Runtime.InteropServices;
using Panda.Core.Catalog;
using Panda.Core.Chores;
using Panda.Core.Cloud;
using Panda.Core.Configuration;
using Panda.Core.Data;
using Panda.Core.Data.Migrations;
using Panda.Core.Demo;
using Panda.Core.Household;
using Panda.Core.Localization;
using Panda.Core.Sounds;
using Panda.Core.Stats;
using Panda.Core.Sync;
using Panda.Core.Ticks;
using Panda.Core.ViewModels;
using Panda.Mobile.Services;

namespace Panda.Mobile;

public static class MauiProgram
{
    private const string ServerVariable = "Panda__SyncServer";
    private const string DemoVariable = "Panda__Demo";
    private const string DataVariable = "Panda__DataDirectory";
#if DEBUG
    private const string CloudVariable = "Panda__CloudDirectory";

    private const string KeyringVariable = "Panda__KeyringDirectory";
#endif

    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("Borderless", (handler, _) =>
        {
#if ANDROID
            handler.PlatformView.Background = null;
#elif IOS
            handler.PlatformView.BorderStyle = UIKit.UITextBorderStyle.None;
#elif WINDOWS
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
        });

#if IOS
        Microsoft.Maui.Handlers.ButtonHandler.Mapper.AppendToMapping("RoundedGradient", (handler, _) =>
            handler.PlatformView.ClipsToBounds = true);
#endif

        var paths = new PandaPaths(DataDirectory);
        var hasExistingData = File.Exists(paths.DatabasePath);
        paths.EnsureDirectoriesExist();

        var settingsPath = Path.Combine(paths.DataDirectory, PandaSettingsFile.FileName);
        var settings = PandaSettingsFile.Load(settingsPath);
        settings.SyncServer = Read(ServerVariable) ?? PandaApp.SyncServer;
        settings.Demo = string.Equals(Read(DemoVariable), bool.TrueString, StringComparison.OrdinalIgnoreCase);

        var store = new PandaSettingsStore(settings, settingsPath);
        var isFirstRun = settings.Language.Length == 0;
        var language = AppLanguages.Resolve(settings.Language, hasExistingData, CultureInfo.CurrentUICulture);
        settings.Language = language.Code;
        TextFormat.Use(language);
        if (isFirstRun)
        {
            store.Save();
        }

        var services = builder.Services;
        services.AddSingleton(settings);
        services.AddSingleton(paths);
        services.AddSingleton<IPandaSettingsStore>(store);
        services.AddSingleton<TimeProvider>(settings.Demo ? new DemoClock(TimeProvider.System) : TimeProvider.System);
        services.AddSingleton(ChoreCatalog.Embedded);
        services.AddSingleton<ISqliteConnectionFactory>(new SqliteConnectionFactory(paths.DatabasePath));
        services.AddSingleton<IDatabaseMigrator>(provider => new DatabaseMigrator(
            provider.GetRequiredService<ISqliteConnectionFactory>(),
            paths.BackupsDirectory,
            provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<ICatalogSynchronizer, CatalogSynchronizer>();
        services.AddSingleton<IMemberRepository, MemberRepository>();
        services.AddSingleton<IChoreRepository, ChoreRepository>();
        services.AddSingleton<ITickService, TickService>();
        services.AddSingleton<IStatsService, StatsService>();
        services.AddSingleton<ISoundPlayer, MobileSoundPlayer>();
        services.AddSingleton(provider => new DatabaseBackup(
            provider.GetRequiredService<ISqliteConnectionFactory>(),
            paths.BackupsDirectory,
            provider.GetRequiredService<TimeProvider>()));

        if (HttpSyncServer.ParseAddress(settings.SyncServer) is { } serverAddress)
        {
            services.AddSingleton(_ => new HttpClient { BaseAddress = serverAddress, Timeout = HttpSyncServer.RequestTimeout });
            services.AddSingleton<ISyncServer, HttpSyncServer>();
        }

        var installation = LoadInstallation(paths);
        services.AddSingleton(installation);
        if (!settings.Demo)
        {
            AddBackup(services, installation);
        }

        services.AddSingleton<SyncStore>();
        services.AddSingleton(provider => new SyncService(
            provider.GetRequiredService<SyncStore>(),
            provider.GetService<ISyncServer>(),
            provider.GetRequiredService<ICatalogSynchronizer>(),
            provider.GetRequiredService<DatabaseBackup>(),
            provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<SyncRunner>();
        services.AddSingleton<SharingViewModel>();
        services.AddSingleton<BackupViewModel>();
        services.AddSingleton<HouseholdSession>();
        services.AddSingleton<HouseholdReset>();
        services.AddSingleton<DemoHousehold>();
        services.AddSingleton<AppPreferences>();
        services.AddSingleton<HomeViewModel>();
        services.AddSingleton<WeekViewModel>();
        services.AddSingleton<RankingViewModel>();
        services.AddSingleton<HouseholdViewModel>();
        services.AddSingleton<WelcomeViewModel>();
        services.AddSingleton(new AppDetails(
            PandaApp.Name,
            PandaApp.Version,
            PandaApp.Author,
            PandaApp.Copyright,
            $"{RuntimeInformation.FrameworkDescription} · {RuntimeInformation.OSDescription}"));
        services.AddSingleton<IShellLauncher, MobileShellLauncher>();
#if ANDROID || IOS
        services.AddSingleton<IQrScanner, QrScanner>();
#endif
        services.AddSingleton<AboutViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<AppStartup>();

        return builder.Build();
    }

#if WINDOWS
    private static string DataDirectory => Read(DataVariable) ?? Path.Combine(AppContext.BaseDirectory, "data");
#else
    private static string DataDirectory => FileSystem.AppDataDirectory;
#endif

    private static Installation LoadInstallation(PandaPaths paths)
    {
#if ANDROID
        return Installation.Load(Path.Combine(Platform.AppContext.NoBackupFilesDir!.AbsolutePath, Installation.FileName));
#else
        var path = Path.Combine(paths.DataDirectory, Installation.FileName);
        var installation = Installation.Load(path);
#if IOS
        Foundation.NSFileManager.SetSkipBackupAttribute(path, true);
#endif
        return installation;
#endif
    }

    private static void AddBackup(IServiceCollection services, Installation installation)
    {
#if IOS
        services.AddSingleton<ICloudStore, ICloudKeyValueStore>();
        services.AddSingleton<IBackupKeyring, ICloudKeychain>();
#endif
#if DEBUG
        if (Read(CloudVariable) is { } directory)
        {
            services.AddSingleton<ICloudStore>(new FolderCloudStore(directory));
            services.AddSingleton<IBackupKeyring>(new FolderKeyring(Read(KeyringVariable) ?? Path.Combine(directory, "Clés")));
        }
#endif
        if (services.Any(service => service.ServiceType == typeof(ICloudStore)))
        {
            services.AddSingleton(new CloudBackupOptions(
                CloudBackupPlace.ICloud, installation.Id, Path.Combine(FileSystem.CacheDirectory, "backup")));
            services.AddSingleton<CloudBackup>();
        }
    }

    private static string? Read(string variable) =>
        Environment.GetEnvironmentVariable(variable) is { Length: > 0 } value ? value : null;
}
