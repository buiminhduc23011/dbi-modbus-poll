using DBI.ModbusPoll.Core;

namespace DBI.ModbusPoll.Tests;

public class LinkWorkerTests
{
    [Fact]
    public async Task CancelQueuedWriteBeforeItReachesTheLink()
    {
        await using var worker = new LinkWorker();
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var first = worker.EnqueueAsync(() => { started.Set(); release.Wait(); return true; });
        try
        {
            Assert.True(started.Wait(TimeSpan.FromSeconds(3)));
            using var ct = new CancellationTokenSource();
            var write = worker.EnqueueAsync<bool>(() => throw new InvalidOperationException("Cancelled write executed"), true, ct.Token);
            ct.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => write);
        }
        finally { release.Set(); }
        await first;
    }

    [Fact]
    public async Task SerializesAndPrioritizesPendingInteractiveWork()
    {
        await using var worker = new LinkWorker();
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var order = new List<int>();
        var first = worker.EnqueueAsync(() => { entered.Set(); release.Wait(); order.Add(0); return 0; });
        Assert.True(entered.Wait(TimeSpan.FromSeconds(5)));
        var poll = worker.EnqueueAsync(() => { order.Add(1); return 1; });
        var interactive = worker.EnqueueAsync(() => { order.Add(2); return 2; }, true);
        release.Set();
        await Task.WhenAll(first, poll, interactive);
        Assert.Equal(new[] { 0, 2, 1 }, order);
    }
}
