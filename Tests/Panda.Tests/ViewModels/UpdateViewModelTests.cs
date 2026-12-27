using System.Diagnostics;
using Panda.Core.Localization;
using Panda.Core.Updates;
using Panda.Core.ViewModels;

namespace Panda.Tests.ViewModels;

[Collection(TestApp.Collection)]
public sealed class UpdateViewModelTests
{
    private static readonly AppUpdate Update = new(new Version(1, 1, 0), InstallationKind.Setup, 10, "abc");

    private readonly FakeUpdater _updater = new();
    private readonly RecordingRestarter _restarter = new();
    private readonly RecordingLauncher _launcher = new();
    private readonly UpdateViewModel _viewModel;

    public UpdateViewModelTests()
    {
        TextFormat.Use(AppLanguages.FromCode(AppLanguages.French));
        _viewModel = new UpdateViewModel(_updater, _restarter, _launcher);
    }

    [Fact]
    public async Task Check_WithoutAnUpdateOrWithoutTheNetwork_ShowsNothing()
    {
        await _viewModel.CheckAsync(TestContext.Current.CancellationToken);
        Assert.False(_viewModel.IsVisible);

        _updater.Find = () => throw new HttpRequestException("hors ligne");
        await _viewModel.CheckAsync(TestContext.Current.CancellationToken);
        Assert.False(_viewModel.IsVisible);
    }

    [Fact]
    public async Task Install_DownloadsThenRestarts()
    {
        await FindAsync();
        Assert.Equal("Panda 1.1.0 est disponible", _viewModel.Message);
        Assert.Equal("Mettre à jour", _viewModel.ActionLabel);

        await _viewModel.InstallCommand.ExecuteAsync(null);
        Assert.Equal("Panda 1.1.0 est prêt", _viewModel.Message);
        Assert.Equal("Redémarrer", _viewModel.ActionLabel);
        Assert.Null(_restarter.Started);

        await _viewModel.InstallCommand.ExecuteAsync(null);
        Assert.Same(_updater.Installer, _restarter.Started);
    }

    [Fact]
    public async Task Install_WhenItFails_CanBeTriedAgain()
    {
        await FindAsync();
        _updater.Failure = new HttpRequestException("coupure");

        await _viewModel.InstallCommand.ExecuteAsync(null);
        Assert.Equal("Mise à jour impossible : coupure", _viewModel.Message);
        Assert.Equal("Réessayer", _viewModel.ActionLabel);
        Assert.False(_viewModel.IsDownloading);

        _updater.Failure = null;
        await _viewModel.InstallCommand.ExecuteAsync(null);
        Assert.Equal("Redémarrer", _viewModel.ActionLabel);
    }

    [Fact]
    public async Task News_OpenTheReleasePage_AndLater_HidesTheBanner()
    {
        await FindAsync();

        _viewModel.OpenPageCommand.Execute(null);
        _viewModel.HideCommand.Execute(null);

        Assert.Equal("https://github.com/mooltymedia/Panda/releases/tag/v1.1.0", Assert.Single(_launcher.Opened));
        Assert.False(_viewModel.IsVisible);
    }

    private async Task FindAsync()
    {
        _updater.Find = () => Update;
        await _viewModel.CheckAsync(TestContext.Current.CancellationToken);
        Assert.True(_viewModel.IsVisible);
    }

    private sealed class FakeUpdater : IAppUpdater
    {
        public Func<AppUpdate?> Find { get; set; } = () => null;

        public Exception? Failure { get; set; }

        public ProcessStartInfo Installer { get; } = new("setup.exe");

        public Task<AppUpdate?> FindAsync(CancellationToken cancellationToken) => Task.FromResult(Find());

        public Task<ProcessStartInfo> PrepareAsync(AppUpdate update, IProgress<double> progress, CancellationToken cancellationToken) =>
            Failure is null ? Task.FromResult(Installer) : Task.FromException<ProcessStartInfo>(Failure);
    }

    private sealed class RecordingRestarter : IAppRestarter
    {
        public ProcessStartInfo? Started { get; private set; }

        public void CloseAndStart(ProcessStartInfo program) => Started = program;
    }
}
