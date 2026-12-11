namespace DBI.ModbusPoll.Core;

/// <summary>Runs synchronous link operations one at a time on a background worker.</summary>
public sealed class LinkWorker : IAsyncDisposable
{
    private readonly object gate = new();
    private readonly Queue<Action> priority = new();
    private readonly Queue<Action> normal = new();
    private readonly SemaphoreSlim available = new(0);
    private readonly Task runner;
    private bool stopping;

    public LinkWorker() => runner = Task.Run(RunAsync);

    public Task<T> EnqueueAsync<T>(Func<T> operation, bool interactive = false) => EnqueueAsync(operation, interactive, default);

    public Task<T> EnqueueAsync<T>(Func<T> operation, bool interactive, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(operation);
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(stopping, this);
            int claimed = 0;
            var registration = ct.Register(() =>
            {
                if (Interlocked.Exchange(ref claimed, 1) == 0) completion.TrySetCanceled(ct);
            });
            (interactive ? priority : normal).Enqueue(() =>
            {
                registration.Dispose();
                if (Interlocked.Exchange(ref claimed, 1) != 0) return;
                try { completion.TrySetResult(operation()); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { completion.TrySetCanceled(ct); }
                catch (Exception ex) { completion.TrySetException(ex); }
            });
            available.Release();
        }
        return completion.Task;
    }

    private async Task RunAsync()
    {
        while (true)
        {
            await available.WaitAsync().ConfigureAwait(false);
            Action? action;
            lock (gate)
            {
                action = priority.Count > 0 ? priority.Dequeue() : normal.Count > 0 ? normal.Dequeue() : null;
                if (action is null && stopping) return;
            }
            action?.Invoke();
        }
    }

    public async ValueTask DisposeAsync()
    {
        lock (gate)
        {
            if (!stopping) { stopping = true; available.Release(); }
        }
        await runner.ConfigureAwait(false);
    }
}
