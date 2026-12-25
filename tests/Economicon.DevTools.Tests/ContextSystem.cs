// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.DevTools.Tests;

/// <summary>
/// A system that does what a test hands it with the context it was run with, which is how the world the
/// tools look at spawns its one entity. A copy of the same helper in the simulation's own tests, for the
/// reason <see cref="RegisteringModule"/> gives.
/// </summary>
internal sealed class ContextSystem(ContextSystem.Act act) : ISystem
{
    internal delegate void Act(in SystemContext context);

    public void Run(in SystemContext context) => act(in context);
}
