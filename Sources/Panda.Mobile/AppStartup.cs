using Panda.Core.Catalog;
using Panda.Core.Cloud;
using Panda.Core.Configuration;
using Panda.Core.Data.Migrations;
using Panda.Core.Demo;
using Panda.Core.Sync;
using Panda.Core.ViewModels;

namespace Panda.Mobile;

public sealed class AppStartup(IServiceProvider services, PandaSettings settings, Installation installation)
{
    public async Task<MainViewModel> RunAsync()
    {
        await Task.Run(PrepareAsync);

        var main = services.GetRequiredService<MainViewModel>();
        main.Sharing.Refresh();
        await main.InitializeAsync();
        return main;
    }

    private async Task PrepareAsync()
    {
        await services.GetRequiredService<IDatabaseMigrator>().MigrateAsync();
        await services.GetRequiredService<ICatalogSynchronizer>().SynchronizeAsync();
        if (settings.Demo)
        {
            await services.GetRequiredService<DemoHousehold>().SeedAsync();
        }

        if (installation.IsNew)
        {
            await services.GetRequiredService<SyncStore>().RenewDeviceAsync();
        }

        await services.GetRequiredService<SyncService>().InitializeAsync();
    }
}
