// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// A system and an invariant in one: the system writes the tick it ran on into the object itself, and the
/// invariant reports a failure unless what it finds there is the tick it is checking. A check that passes is
/// a check that read what a system of the same tick wrote.
/// </summary>
internal sealed class SameTickWitness : ISystem, IInvariant
{
    private long _written = -1;

    /// <summary>How many checks this invariant has been asked for.</summary>
    internal int Checks { get; private set; }

    public void Run(in SystemContext context) => _written = context.Tick;

    public void Check(in InvariantContext context)
    {
        Checks++;
        if (_written != context.Tick)
        {
            context.Fail(FormattableString.Invariant(
                $"the tick's own system wrote tick {_written}, not {context.Tick}"));
        }
    }
}
