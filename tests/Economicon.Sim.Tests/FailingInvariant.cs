// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// An invariant whose rule is broken from <paramref name="notBefore"/> on, reporting the message it was made
/// with. It reports rather than throws, which is what lets one check list every rule the tick broke.
/// </summary>
internal sealed class FailingInvariant(string message, long notBefore = 0) : IInvariant
{
    public void Check(in InvariantContext context)
    {
        if (context.Tick >= notBefore)
        {
            context.Fail(message);
        }
    }
}
