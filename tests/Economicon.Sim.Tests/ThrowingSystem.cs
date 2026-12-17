// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// A system with a bug in it: on <paramref name="onTick"/> it throws something that is not an overflow, which
/// is an engine error however the world's rules are set.
/// </summary>
internal sealed class ThrowingSystem(long onTick = 0) : ISystem
{
    public void Run(in SystemContext context)
    {
        if (context.Tick == onTick)
        {
            throw new InvalidOperationException("This system cannot do its work.");
        }
    }
}
