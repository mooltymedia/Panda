using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Panda.Core.Configuration;

namespace Panda.Core.ViewModels;

public partial class AboutViewModel(AppDetails details, PandaPaths paths, IShellLauncher launcher) : ObservableObject
{
    public string Name { get; } = details.Name;

    public string Version { get; } = details.Version;

    public string Author { get; } = details.Author;

    public string Copyright { get; } = details.Copyright;

    public string Runtime { get; } = details.Runtime;

    public string DataDirectory { get; } = paths.DataDirectory;

    [RelayCommand]
    private void OpenDataDirectory()
    {
        if (Directory.Exists(DataDirectory))
        {
            launcher.Open(DataDirectory);
        }
    }
}