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

    public Task<T> EnqueueAsync<T>(Func<T> operation, bool interactive = false)
    {
        ArgumentNullException.ThrowIfNull(operation);
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(stopping, this);
            (interactive ? priority : normal).Enqueue(() =>
            {
                try { completion.TrySetResult(operation()); }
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
