// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>Where one serve's own work runs, so the code driving it does not care which thread that is.</summary>
internal interface IServeThread
{
    /// <summary>Whether the serve has still to finish, which includes one waiting for a thread.</summary>
    public bool IsAlive { get; }

    public void Start();

    /// <summary>Waits for the serve to finish, answering whether it did within <paramref name="time"/>.</summary>
    public bool Join(TimeSpan time);
}
