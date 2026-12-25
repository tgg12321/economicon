// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace TestMod.Throws;

/// <summary>The system of <see cref="TillThatJams"/>: every tick of it throws from the mod's own code.</summary>
internal sealed class JammingTill : ISystem
{
    public void Run(in SystemContext context) => Jams.Now();
}
