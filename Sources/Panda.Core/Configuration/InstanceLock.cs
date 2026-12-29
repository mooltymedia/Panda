using System.Diagnostics;

namespace Panda.Core.Configuration;

public sealed class InstanceLock : IDisposable
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(200);

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showRequested;
    private readonly EventWaitHandle _shown;
    private RegisteredWaitHandle? _registration;

    private InstanceLock(Mutex mutex, string name)
    {
        _mutex = mutex;
        _showRequested = CreateShowRequested(name);
        _shown = CreateShown(name);
    }

    public static InstanceLock? TryAcquire(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        try
        {
            var mutex = new Mutex(false, name, out var isFirst);
            if (isFirst)
            {
                return new InstanceLock(mutex, name);
            }

            mutex.Dispose();
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static InstanceLockResult AcquireOrShowExisting(string name, TimeSpan timeout)
    {
        if (TryAcquire(name) is { } free)
        {
            return new InstanceLockResult(free, false);
        }

        try
        {
            using var showRequested = CreateShowRequested(name);
            using var shown = CreateShown(name);
            shown.Reset();

            var elapsed = Stopwatch.StartNew();
            while (elapsed.Elapsed < timeout)
            {
                showRequested.Set();
                if (shown.WaitOne(RetryDelay))
                {
                    return new InstanceLockResult(null, true);
                }

                if (TryAcquire(name) is { } released)
                {
                    return new InstanceLockResult(released, false);
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
        }

        return new InstanceLockResult(null, false);
    }

    public void OnShowRequested(Action<Action> show)
    {
        ArgumentNullException.ThrowIfNull(show);

        _registration = ThreadPool.RegisterWaitForSingleObject(
            _showRequested,
            (_, _) => show(ConfirmShown),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _registration?.Unregister(null);
        _mutex.Dispose();
        _showRequested.Dispose();
        _shown.Dispose();
    }

    private void ConfirmShown()
    {
        try
        {
            _shown.Set();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private static EventWaitHandle CreateShowRequested(string name) => new(false, EventResetMode.AutoReset, $"{name}.Show");

    private static EventWaitHandle CreateShown(string name) => new(false, EventResetMode.AutoReset, $"{name}.Shown");
}
