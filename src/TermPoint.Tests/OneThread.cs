using System.Collections.Concurrent;

namespace TermPoint.Tests;

/// <summary>
/// Runs an async test on one thread, as the app's UI thread does: every continuation comes back to it in order, so view
/// model code that reads the database after an await never overlaps the test's own use of the connection. Work given to
/// <see cref="Task.Run(Action)"/> still runs on the thread pool.
/// </summary>
internal static class OneThread
{
    /// <summary>
    /// Runs the test on the calling thread and returns when it has ended. Continuations of other work still outstanding
    /// then are dropped, so nothing of the test's touches the database while the test class is disposed.
    /// </summary>
    /// <param name="test">The test.</param>
    /// <exception cref="Exception">Whatever the test threw, unwrapped.</exception>
    public static void Run(Func<Task> test)
    {
        var before = SynchronizationContext.Current;
        var queue = new Queue();
        SynchronizationContext.SetSynchronizationContext(queue);
        try
        {
            var running = test();
            running.ContinueWith(_ => queue.Post(_ => { }, null), TaskScheduler.Default);   // wakes the loop at the end
            while (!running.IsCompleted) queue.RunNext();
            running.GetAwaiter().GetResult();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(before);
        }
    }

    /// <summary>The thread's queue of continuations.</summary>
    private sealed class Queue : SynchronizationContext
    {
        private readonly BlockingCollection<(SendOrPostCallback Call, object? State)> _calls = [];

        /// <inheritdoc/>
        public override void Post(SendOrPostCallback d, object? state) => _calls.Add((d, state));

        /// <summary>Waits for the next continuation and runs it.</summary>
        public void RunNext()
        {
            var (call, state) = _calls.Take();
            call(state);
        }
    }
}
