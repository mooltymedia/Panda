using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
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
using Panda.Core.Updates;
using Panda.Core.ViewModels;
using Panda.Services;

namespace Panda;

public partial class App : Application
{
    private static readonly Uri LightPalette = new("/Themes/Light.xaml", UriKind.Relative);
    private static readonly Uri DarkPalette = new("/Themes/Dark.xaml", UriKind.Relative);

    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan InstanceTimeout = TimeSpan.FromSeconds(12);

    private InstanceLock? _instanceLock;
    private IHost? _host;
    private PandaPaths? _paths;
    private ResourceDictionary? _palette;
    private MainViewModel? _main;
    private UpdateViewModel? _update;
    private MainWindow? _window;
    private bool _isCapturing;

    private static string HomeDirectory => StorePackage.DataDirectory ?? AppContext.BaseDirectory;

    protected override async void OnStartup(StartupEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

        try
        {
            if (UpdateCommand.Parse(e.Args) is { } updateCommand)
            {
                await InstallUpdateAsync(updateCommand);
                return;
            }

            if (await AcquireInstanceAsync(e.Args))
            {
                await StartAsync(e.Args);
            }
        }
        catch (Exception exception)
        {
            Report(exception);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            var restarter = _host.Services.GetRequiredService<AppRestarter>();
            _host.StopAsync(StopTimeout).GetAwaiter().GetResult();
            if (_host.Services.GetService<AutomaticBackup>() is { } backup)
            {
                Task.Run(backup.StopAsync).Wait(StopTimeout);
            }

            _host.Dispose();
            _instanceLock?.Dispose();
            restarter.StartNextIfRequested();
        }

        base.OnExit(e);
    }

    private static bool IsMissingFile(Exception exception) =>
        exception is FileNotFoundException or DirectoryNotFoundException or TypeLoadException or DllNotFoundException;

    private static void UseSavedLanguage(string[] arguments)
    {
        PandaSettings? settings = null;
        try
        {
            var configuration = new ConfigurationBuilder()
                .AddJsonFile(Path.Combine(HomeDirectory, PandaSettingsFile.FileName), optional: true, reloadOnChange: false)
                .AddEnvironmentVariables()
                .AddCommandLine(arguments);
            settings = configuration.Build().GetSection(PandaSettings.SectionName).Get<PandaSettings>() ?? new PandaSettings();
            var dataDirectory = PandaPaths.FromSettings(settings, HomeDirectory).DataDirectory;
            settings = configuration
                .AddJsonFile(Path.Combine(dataDirectory, PandaSettingsFile.FileName), optional: true, reloadOnChange: false)
                .Build().GetSection(PandaSettings.SectionName).Get<PandaSettings>() ?? settings;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
        }

        TextFormat.Use(AppLanguages.Resolve(settings?.Language, hasExistingData: false, CultureInfo.CurrentUICulture));
    }

    private async Task<bool> AcquireInstanceAsync(string[] arguments)
    {
        var options = new ConfigurationBuilder().AddEnvironmentVariables().AddCommandLine(arguments).Build();
        if (!string.IsNullOrWhiteSpace(options[$"{PandaSettings.SectionName}:{nameof(PandaSettings.CaptureDirectory)}"]))
        {
            return true;
        }

        ForegroundWindow.AllowOtherProcesses();
        var result = await Task.Run(() => InstanceLock.AcquireOrShowExisting(AppInfo.InstanceName, InstanceTimeout));
        if (result.Lock is null)
        {
            if (!result.ExistingWasShown)
            {
                UseSavedLanguage(arguments);
                MessageBox.Show(Strings.Startup_AlreadyOpen, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            }

            Shutdown();
            return false;
        }

        _instanceLock = result.Lock;
        _instanceLock.OnShowRequested(confirm => Dispatcher.BeginInvoke(() => ShowExisting(confirm)));
        return true;
    }

    private void ShowExisting(Action confirm)
    {
        if (_window is { IsLoaded: false })
        {
            return;
        }

        if (_window is not null)
        {
            ForegroundWindow.Show(_window);
        }

        confirm();
    }

    private async Task InstallUpdateAsync(UpdateCommand command)
    {
        TextFormat.Use(AppLanguages.Resolve(null, hasExistingData: false, CultureInfo.CurrentUICulture));

        try
        {
            await command.InstallAsync(AppContext.BaseDirectory);
        }
        catch (Exception exception)
        {
            MessageBox.Show(TextFormat.Fill(Strings.Update_InstallFailed, exception.Message), AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        Process.Start(new ProcessStartInfo(command.ExecutablePath, command.Arguments))?.Dispose();
        Shutdown();
    }

    private async Task StartAsync(string[] arguments)
    {
        var homeDirectory = HomeDirectory;
        Directory.CreateDirectory(homeDirectory);
        var settingsPath = Path.Combine(homeDirectory, PandaSettingsFile.FileName);
        PandaSettingsFile.EnsureExists(settingsPath);

        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { Args = arguments });
        builder.Configuration
            .AddJsonFile(settingsPath, optional: true, reloadOnChange: false)
            .AddEnvironmentVariables()
            .AddCommandLine(arguments);

        var settings = builder.Configuration.GetSection(PandaSettings.SectionName).Get<PandaSettings>() ?? new PandaSettings();
        var paths = PandaPaths.FromSettings(settings, homeDirectory);
        var hasExistingData = File.Exists(paths.DatabasePath);
        paths.EnsureDirectoriesExist();
        _paths = paths;

        var dataSettingsPath = Path.Combine(paths.DataDirectory, PandaSettingsFile.FileName);
        if (!string.Equals(Path.GetFullPath(settingsPath), dataSettingsPath, StringComparison.OrdinalIgnoreCase))
        {
            if (!File.Exists(dataSettingsPath))
            {
                PandaSettingsFile.SaveUserSettings(dataSettingsPath, settings);
            }

            builder.Configuration
                .AddJsonFile(dataSettingsPath, optional: true, reloadOnChange: false)
                .AddEnvironmentVariables()
                .AddCommandLine(arguments);
            settings = builder.Configuration.GetSection(PandaSettings.SectionName).Get<PandaSettings>() ?? settings;
            settingsPath = dataSettingsPath;
        }

        _isCapturing = !string.IsNullOrWhiteSpace(settings.CaptureDirectory);

        var language = AppLanguages.Resolve(settings.Language, hasExistingData, CultureInfo.CurrentUICulture);
        settings.Language = language.Code;
        TextFormat.Use(language);

        if (_isCapturing)
        {
            ScreenCapture.TraceBindings(settings.CaptureDirectory);
            settings.ActiveMemberId = string.Empty;
            settings.CelebratedWeek = string.Empty;
        }

        IPandaSettingsStore store = _isCapturing ? new MemorySettingsStore(settings) : new PandaSettingsStore(settings, settingsPath);
        ConfigureServices(builder.Services, settings, paths, store);
        if (!_isCapturing && !settings.Demo)
        {
            AddBackup(builder.Services, settings, paths);
        }

        var syncServer = string.IsNullOrWhiteSpace(settings.SyncServer) ? AppInfo.SyncServer : settings.SyncServer;
        if (HttpSyncServer.ParseAddress(syncServer) is { } serverAddress)
        {
            builder.Services.AddSingleton(_ => new HttpClient { BaseAddress = serverAddress, Timeout = HttpSyncServer.RequestTimeout });
            builder.Services.AddSingleton<ISyncServer, HttpSyncServer>();
        }

        _host = builder.Build();
        await _host.StartAsync();

        var services = _host.Services;
        await services.GetRequiredService<IDatabaseMigrator>().MigrateAsync();
        await services.GetRequiredService<ICatalogSynchronizer>().SynchronizeAsync();
        if (settings.Demo)
        {
            await services.GetRequiredService<DemoHousehold>().SeedAsync();
        }

        var sync = services.GetRequiredService<SyncService>();
        await sync.InitializeAsync();

        _main = services.GetRequiredService<MainViewModel>();
        _main.Sharing.Refresh();
        await _main.InitializeAsync();
        _main.Preferences.PropertyChanged += OnPreferencesChanged;

        _update = services.GetRequiredService<UpdateViewModel>();

        ApplyTheme(_main.Preferences.IsDarkTheme);
        var window = ShowWindow();

        if (_isCapturing)
        {
            await ScreenCapture.RunAsync(window, _main, settings.CaptureDirectory);
            Shutdown();
            return;
        }

        services.GetService<AutomaticBackup>()?.Start();

        if (sync.IsAvailable)
        {
            sync.StatusChanged += OnSyncStatusChanged;
            sync.RemoteChangesApplied += OnRemoteChangesApplied;
            services.GetRequiredService<SyncRunner>().Start();
        }

        await _update.CheckAsync(services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping);
    }

    private static void ConfigureServices(IServiceCollection services, PandaSettings settings, PandaPaths paths, IPandaSettingsStore store)
    {
        services.AddSingleton(settings);
        services.AddSingleton(paths);
        services.AddSingleton(store);
        services.AddSingleton(TimeProvider.System);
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
        services.AddSingleton<ISoundPlayer, WaveSoundPlayer>();
        services.AddSingleton(provider => new DatabaseBackup(
            provider.GetRequiredService<ISqliteConnectionFactory>(),
            paths.BackupsDirectory,
            provider.GetRequiredService<TimeProvider>()));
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
            AppInfo.Name,
            AppInfo.Version,
            AppInfo.Author,
            AppInfo.Copyright,
            $"{RuntimeInformation.FrameworkDescription} · {RuntimeInformation.OSDescription}"));
        services.AddSingleton<IShellLauncher, ShellLauncher>();
        services.AddSingleton<IUpdateClient>(_ => new UpdateClient(CreateUpdateHttpClient()));
        services.AddSingleton<IAppUpdater, AppUpdater>();
        services.AddSingleton<AppRestarter>();
        services.AddSingleton<IAppRestarter>(provider => provider.GetRequiredService<AppRestarter>());
        services.AddSingleton<UpdateViewModel>();
        services.AddSingleton<AboutViewModel>();
        services.AddSingleton<MainViewModel>();
    }

    private static void AddBackup(IServiceCollection services, PandaSettings settings, PandaPaths paths)
    {
        var directory = string.IsNullOrWhiteSpace(settings.BackupDirectory) ? StorePackage.BackupDirectory : settings.BackupDirectory;
        if (directory is null)
        {
            return;
        }

        services.AddSingleton<ICloudStore>(new FolderCloudStore(directory));
        services.AddSingleton(_ => new CloudBackupOptions(
            CloudBackupPlace.Documents,
            Installation.Load(Path.Combine(paths.DataDirectory, Installation.FileName)).Id,
            Path.Combine(paths.BackupsDirectory, "Travail")));
        services.AddSingleton<CloudBackup>();
        services.AddSingleton<AutomaticBackup>();
    }

    private static HttpClient CreateUpdateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(1) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"{AppInfo.Name}/{AppInfo.Version}");
        return client;
    }

    private MainWindow ShowWindow()
    {
        var previous = _window;
        var window = new MainWindow(_main!, _update!);
        if (previous is not null)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = previous.Left;
            window.Top = previous.Top;
            window.Width = previous.Width;
            window.Height = previous.Height;
            window.WindowState = previous.WindowState;
        }

        window.Closed += OnWindowClosed;
        _window = window;
        MainWindow = window;
        window.Show();
        previous?.Close();
        return window;
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        if (ReferenceEquals(sender, _window))
        {
            Shutdown();
        }
    }

    private async void OnPreferencesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_main is null)
        {
            return;
        }

        if (e.PropertyName == nameof(AppPreferences.IsDarkTheme))
        {
            ApplyTheme(_main.Preferences.IsDarkTheme);
        }
        else if (e.PropertyName == nameof(AppPreferences.Language))
        {
            await _main.RefreshAsync();
            ShowWindow();
        }
    }

    private void OnSyncStatusChanged(object? sender, EventArgs e) =>
        Dispatcher.InvokeAsync(() => _main?.Sharing.Refresh());

    private void OnRemoteChangesApplied(object? sender, EventArgs e) =>
        Dispatcher.InvokeAsync(ReloadAfterRemoteChangesAsync);

    private async Task ReloadAfterRemoteChangesAsync()
    {
        if (_main is null)
        {
            return;
        }

        try
        {
            await _main.ReloadAsync();
        }
        catch (Exception exception)
        {
            WriteLog(exception);
        }
    }

    private void ApplyTheme(bool isDark)
    {
        var palette = new ResourceDictionary { Source = isDark ? DarkPalette : LightPalette };
        Resources.MergedDictionaries.Add(palette);
        if (_palette is not null)
        {
            Resources.MergedDictionaries.Remove(_palette);
        }

        _palette = palette;
        ThemeMode = isDark ? ThemeMode.Dark : ThemeMode.Light;
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Report(e.Exception);
        e.Handled = true;

        if (_isCapturing || _window is null)
        {
            Shutdown(1);
        }
    }

    private void Report(Exception exception)
    {
        var logPath = WriteLog(exception);
        if (_isCapturing)
        {
            return;
        }

        var reason = IsMissingFile(exception) ? Strings.Startup_MissingFiles : exception.Message;
        var message = TextFormat.Fill(Strings.Startup_Failed_Format, reason);
        MessageBox.Show(logPath is null ? message : $"{message}\n\n{logPath}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private string? WriteLog(Exception exception)
    {
        try
        {
            var directory = _paths?.LogsDirectory ?? Path.Combine(HomeDirectory, "Journaux");
            Directory.CreateDirectory(directory);

            var now = DateTimeOffset.Now;
            var logPath = Path.Combine(directory, $"{now:yyyy-MM-dd}.log");
            File.AppendAllText(logPath, $"{now:O} {AppInfo.Name} {AppInfo.Version}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}");
            return logPath;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
