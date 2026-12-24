// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>A serve on a thread of its own, as a shell starts the program.</summary>
internal sealed class ServeOnItsOwnThread : IServeThread
{
    private readonly Thread _thread;

    public ServeOnItsOwnThread(Action serve) =>
        _thread = new Thread(() => serve()) { IsBackground = true, Name = "econ serve under test" };

    public bool IsAlive => _thread.IsAlive;

    public void Start() => _thread.Start();

    public bool Join(TimeSpan time) => _thread.Join(time);
}
