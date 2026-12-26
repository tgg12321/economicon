// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What a measuring presentation scene does to a host before its first measured frame: wait for a state the
/// simulation or the renderer has to reach. Shared by the scenes that open a host (<see cref="HostLoad"/>,
/// <see cref="HeaviestWorldLoad"/>), which both wait out their session's setup the same way.
/// </summary>
internal static class HostStart
{
    // Long enough for a session to start and a texel to reach any GPU the engine runs on, short enough that a
    // scene which will never reach its state fails the run rather than hanging it.
    private const int WaitMilliseconds = 10_000;

    /// <summary>Spins until <paramref name="done"/> holds.</summary>
    /// <exception cref="TimeoutException">It did not hold in time, so the setup never finished.</exception>
    internal static void Until(Func<bool> done)
    {
        if (!SpinWait.SpinUntil(done, WaitMilliseconds))
        {
            throw new TimeoutException("Host setup failed to reach the requested session state.");
        }
    }
}
