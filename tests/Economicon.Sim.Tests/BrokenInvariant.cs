// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// An invariant whose rule is never kept: every check it is asked for counts and then throws. A world that
/// never checks it neither throws nor counts, which is how a test shows that checks really are off.
/// </summary>
internal sealed class BrokenInvariant : IInvariant
{
    /// <summary>How many checks this invariant has been asked for.</summary>
    internal int Checks { get; private set; }

    public void Check(in InvariantContext context)
    {
        Checks++;
        throw new InvalidOperationException("The rule this invariant checks is never kept.");
    }
}
