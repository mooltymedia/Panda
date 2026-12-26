using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Panda.Core.Configuration;
using Panda.Core.Localization;

namespace Panda.Core.ViewModels;

public partial class AppPreferences : ObservableObject
{
    private readonly IPandaSettingsStore _store;
    private readonly bool _isReady;

    public AppPreferences(IPandaSettingsStore store)
    {
        ArgumentNullException.ThrowIfNull(store);

        _store = store;
        Language = AppLanguages.FromCode(store.Settings.Language);
        IsDarkTheme = AppThemes.IsDark(store.Settings.Theme);
        Sounds = store.Settings.Sounds;
        Animations = store.Settings.Animations;
        _isReady = true;
    }

    public IReadOnlyList<AppLanguage> Languages { get; } = AppLanguages.All;

    [ObservableProperty]
    public partial AppLanguage Language { get; set; }

    [ObservableProperty]
    public partial bool IsDarkTheme { get; set; }

    [ObservableProperty]
    public partial bool Sounds { get; set; }

    [ObservableProperty]
    public partial bool Animations { get; set; }

    partial void OnLanguageChanged(AppLanguage value)
    {
        if (!_isReady || value is null)
        {
            return;
        }

        _store.Settings.Language = value.Code;
        TextFormat.Use(value);
        _store.Save();
    }

    partial void OnIsDarkThemeChanged(bool value)
    {
        _store.Settings.Theme = value ? AppThemes.Dark : AppThemes.Light;
        Save();
    }

    partial void OnSoundsChanged(bool value)
    {
        _store.Settings.Sounds = value;
        Save();
    }

    partial void OnAnimationsChanged(bool value)
    {
        _store.Settings.Animations = value;
        Save();
    }

    [RelayCommand]
    private void ToggleTheme() => IsDarkTheme = !IsDarkTheme;

    private void Save()
    {
        if (_isReady)
        {
            _store.Save();
        }
    }
}
