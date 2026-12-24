// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>A serve waiting for, and then running on, the main thread a program lent it.</summary>
internal sealed class ServeOnTheMainThread : IServeThread
{
    private readonly Action _serve;
    private readonly Action<ServeOnTheMainThread> _queue;
    private readonly TaskCompletionSource _finished = new();

    public ServeOnTheMainThread(Action serve, Action<ServeOnTheMainThread> queue)
    {
        _serve = serve;
        _queue = queue;
    }

    public bool IsAlive => !_finished.Task.IsCompleted;

    public void Start() => _queue(this);

    public bool Join(TimeSpan time) => _finished.Task.Wait(time);

    /// <summary>Runs the serve on the thread that calls this, and lets whoever is waiting know it ended.</summary>
    public void RunHere()
    {
        try
        {
            _serve();
        }
        finally
        {
            _ = _finished.TrySetResult();
        }
    }

    /// <summary>Marks a serve nobody ever reached as finished, so nothing waits on it.</summary>
    public void Abandon() => _finished.TrySetResult();
}
