using System.ComponentModel;
using System.Diagnostics;
using Panda.Core.Cloud;
using Panda.Core.Configuration;
using Panda.Core.Localization;
using Panda.Core.Sync;
using Panda.Core.ViewModels;
using Panda.Mobile.Controls;
using Panda.Mobile.Pages;
using Panda.Mobile.Services;
using Panda.Mobile.Themes;

namespace Panda.Mobile;

public partial class App : Application
{
    private const double PhoneWidth = 412;
    private const double PhoneHeight = 860;

    private readonly IServiceProvider _services;
    private readonly PandaPaths _paths;
    private readonly IQrScanner? _scanner;
    private Task<MainViewModel>? _startup;
    private MainViewModel? _main;
    private Window? _window;

    public App(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _services = services;
        _paths = services.GetRequiredService<PandaPaths>();
        _scanner = services.GetService<IQrScanner>();
        InitializeComponent();

        var settings = services.GetRequiredService<PandaSettings>();
        Motion.IsEnabled = settings.Animations;
        ApplyTheme(AppThemes.IsDark(settings.Theme));
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(_main is null ? new StartPage() : new MainPage(_main, _scanner)) { Title = PandaApp.Name };
        if (DeviceInfo.Platform == DevicePlatform.WinUI)
        {
            window.Width = PhoneWidth;
            window.Height = PhoneHeight;
        }

        window.Resumed += OnResumed;
        window.Stopped += OnStopped;
        _window = window;

        if (_main is null)
        {
            _ = ShowAsync(window);
        }

        return window;
    }

    private async Task ShowAsync(Window window)
    {
        try
        {
            _startup ??= StartAsync();
            var main = await _startup;
            var page = new MainPage(main, _scanner);
#if ANDROID
            page.Loaded += (_, _) => Platform.CurrentActivity?.Window?.SetBackgroundDrawableResource(Android.Resource.Color.White);
#endif
            window.Page = page;
        }
        catch (Exception exception)
        {
            _startup = null;
            WriteLog(exception);
            (window.Page as StartPage)?.ShowError(TextFormat.Fill(Strings.Startup_Failed_Format, exception.Message));
        }
    }

    private async Task<MainViewModel> StartAsync()
    {
        var main = await _services.GetRequiredService<AppStartup>().RunAsync();
        main.Preferences.PropertyChanged += OnPreferencesChanged;
        _main = main;

        if (_services.GetService<CloudBackup>() is { } backup)
        {
            backup.Changed += OnBackupChanged;
            OnBackupChanged(this, EventArgs.Empty);
        }

        var sync = _services.GetRequiredService<SyncService>();
        if (sync.IsAvailable)
        {
            sync.StatusChanged += OnSyncStatusChanged;
            sync.RemoteChangesApplied += OnRemoteChangesApplied;
            _services.GetRequiredService<SyncRunner>().Start();
        }

        return main;
    }

    private async void OnPreferencesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_main is null)
        {
            return;
        }

        switch (e.PropertyName)
        {
            case nameof(AppPreferences.IsDarkTheme):
                ApplyTheme(_main.Preferences.IsDarkTheme);
                break;
            case nameof(AppPreferences.Animations):
                Motion.IsEnabled = _main.Preferences.Animations;
                break;
            case nameof(AppPreferences.Language):
                await ShowLanguageAsync(_main);
                break;
        }
    }

    private async Task ShowLanguageAsync(MainViewModel main)
    {
        try
        {
            await main.ReloadAsync();
            if (_window is { } window)
            {
                (window.Page as MainPage)?.Detach();
                window.Page = new MainPage(main, _scanner);
            }
        }
        catch (Exception exception)
        {
            WriteLog(exception);
        }
    }

    private void OnSyncStatusChanged(object? sender, EventArgs e) =>
        Dispatcher.Dispatch(() => _main?.Sharing.Refresh());

    private void OnRemoteChangesApplied(object? sender, EventArgs e) =>
        Dispatcher.Dispatch(() => _ = ReloadAsync());

    private void OnBackupChanged(object? sender, EventArgs e) =>
        Dispatcher.Dispatch(() => _ = _main is { IsWelcomeVisible: true } main
            ? main.Backup.RefreshOfferAsync()
            : _main?.Backup.ShowStatusAsync());

    private void OnResumed(object? sender, EventArgs e)
    {
        Dispatcher.Dispatch(() => _ = ReloadAsync());
        OnBackupChanged(this, EventArgs.Empty);
    }

    private void OnStopped(object? sender, EventArgs e)
    {
        if (_services.GetService<CloudBackup>() is { } backup)
        {
            _ = BackgroundWork.RunAsync(() => Task.Run(() => backup.SaveAsync()));
        }
    }

    private async Task ReloadAsync()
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
        Palette.Apply(Resources, isDark);
        UserAppTheme = isDark ? AppTheme.Dark : AppTheme.Light;
    }

    private void WriteLog(Exception exception)
    {
        Debug.WriteLine(exception);

        try
        {
            Directory.CreateDirectory(_paths.LogsDirectory);
            var now = DateTimeOffset.Now;
            File.AppendAllText(
                Path.Combine(_paths.LogsDirectory, $"{now:yyyy-MM-dd}.log"),
                $"{now:O} {PandaApp.Name} {PandaApp.Version}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
