// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>A system that does nothing, for the tests that only care where it comes in the order.</summary>
internal sealed class NothingSystem : ISystem
{
    public void Run(in SystemContext context)
    {
    }
}
