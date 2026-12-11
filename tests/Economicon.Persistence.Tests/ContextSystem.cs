// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A system that does what a test hands it with the context it was run with: how a test reaches a world from
/// inside a running tick.
/// </summary>
internal sealed class ContextSystem(ContextSystem.Act act) : ISystem
{
    internal delegate void Act(in SystemContext context);

    public void Run(in SystemContext context) => act(in context);
}
