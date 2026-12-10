// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// A system that does what a test hands it with the context it was run with: how a test records a spawn or
/// a removal through the calls a mod's system uses.
/// </summary>
internal sealed class ContextSystem(ContextSystem.Act act) : ISystem
{
    internal delegate void Act(in SystemContext context);

    public void Run(in SystemContext context) => act(in context);
}
