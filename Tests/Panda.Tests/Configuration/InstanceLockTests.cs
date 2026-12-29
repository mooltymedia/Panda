using Panda.Core.Configuration;

namespace Panda.Tests.Configuration;

public sealed class InstanceLockTests
{
    private static readonly TimeSpan LongTimeout = TimeSpan.FromSeconds(10);

    private readonly string _name = $"MooltyMedia.Panda.Tests.{Guid.NewGuid():N}";

    [Fact]
    public void TryAcquire_AllowsOneInstancePerName()
    {
        using var first = InstanceLock.TryAcquire(_name);
        using var other = InstanceLock.TryAcquire(_name + ".Dev");

        Assert.NotNull(first);
        Assert.NotNull(other);
        Assert.Null(InstanceLock.TryAcquire(_name));
    }

    [Fact]
    public void TryAcquire_AfterTheFirstIsClosed_Succeeds()
    {
        InstanceLock.TryAcquire(_name)!.Dispose();

        using var next = InstanceLock.TryAcquire(_name);

        Assert.NotNull(next);
    }

    [Fact]
    public void AcquireOrShowExisting_AsksTheOpenInstanceToShow()
    {
        using var first = InstanceLock.TryAcquire(_name)!;
        var showCount = 0;
        first.OnShowRequested(confirm =>
        {
            Interlocked.Increment(ref showCount);
            confirm();
        });

        for (var attempt = 1; attempt <= 2; attempt++)
        {
            var before = Volatile.Read(ref showCount);
            var result = InstanceLock.AcquireOrShowExisting(_name, LongTimeout);

            Assert.Null(result.Lock);
            Assert.True(result.ExistingWasShown);
            Assert.True(Volatile.Read(ref showCount) > before);
        }
    }

    [Fact]
    public async Task AcquireOrShowExisting_SeveralAtOnce_AllGetAnAnswer()
    {
        using var first = InstanceLock.TryAcquire(_name)!;
        first.OnShowRequested(confirm => confirm());

        var results = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => Task.Run(() => InstanceLock.AcquireOrShowExisting(_name, LongTimeout), TestContext.Current.CancellationToken)));

        Assert.All(results, result =>
        {
            Assert.Null(result.Lock);
            Assert.True(result.ExistingWasShown);
        });
    }

    [Fact]
    public async Task AcquireOrShowExisting_WhenTheOpenInstanceIsClosing_TakesItsPlace()
    {
        var first = InstanceLock.TryAcquire(_name)!;
        var next = Task.Run(() => InstanceLock.AcquireOrShowExisting(_name, LongTimeout), TestContext.Current.CancellationToken);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        first.Dispose();

        var result = await next;

        using (result.Lock)
        {
            Assert.NotNull(result.Lock);
            Assert.False(result.ExistingWasShown);
        }
    }

    [Fact]
    public void AcquireOrShowExisting_WhenTheOpenInstanceDoesNotAnswer_GivesUp()
    {
        using var first = InstanceLock.TryAcquire(_name);

        var result = InstanceLock.AcquireOrShowExisting(_name, TimeSpan.FromMilliseconds(500));

        Assert.Null(result.Lock);
        Assert.False(result.ExistingWasShown);
    }
}
