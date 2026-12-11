// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// A system that runs an action directly every tick, as an AI system does, and keeps the verdict it was
/// handed: the reason goes back to the caller and nowhere else.
/// </summary>
internal sealed class CallingSystem(WorldAction<Posting> action, Posting input) : ISystem
{
    /// <summary>The verdict of the last call, the default one until the system has run.</summary>
    internal ActionVerdict Verdict { get; private set; }

    /// <summary>How many times the system has called the action.</summary>
    internal int Calls { get; private set; }

    public void Run(in SystemContext context)
    {
        Verdict = action.Run(in context, input);
        Calls++;
    }
}
