// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// A system with a bug in it: it throws something that is not an overflow, which is an engine error however
/// the world's rules are set.
/// </summary>
internal sealed class ThrowingSystem : ISystem
{
    public void Run(in SystemContext context) =>
        throw new InvalidOperationException("This system cannot do its work.");
}
