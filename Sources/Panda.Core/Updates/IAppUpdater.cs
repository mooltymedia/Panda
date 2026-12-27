using System.Diagnostics;

namespace Panda.Core.Updates;

public interface IAppUpdater
{
    Task<AppUpdate?> FindAsync(CancellationToken cancellationToken);

    Task<ProcessStartInfo> PrepareAsync(AppUpdate update, IProgress<double> progress, CancellationToken cancellationToken);
}
