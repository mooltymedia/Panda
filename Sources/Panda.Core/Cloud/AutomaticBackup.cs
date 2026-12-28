using System.Diagnostics;

namespace Panda.Core.Cloud;

public sealed class AutomaticBackup(CloudBackup backup, TimeProvider timeProvider) : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    private readonly CancellationTokenSource _stopping = new();

    private Task _saving = Task.CompletedTask;

    public void Start() => _saving = Task.Run(() => SaveRegularlyAsync(_stopping.Token));

    public async Task StopAsync()
    {
        await _stopping.CancelAsync();
        await _saving;
        await SaveAsync(CancellationToken.None);
    }

    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await backup.SaveAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Trace.TraceError(exception.ToString());
        }
    }

    public void Dispose() => _stopping.Dispose();

    private async Task SaveRegularlyAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(Interval, timeProvider);
            do
            {
                await SaveAsync(cancellationToken);
            }
            while (await timer.WaitForNextTickAsync(cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }
    }
}
