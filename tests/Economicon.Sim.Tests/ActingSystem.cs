// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// A system that does what a test hands it, with the number of the tick being run: how a test says in one
/// line which store a system touches and how.
/// </summary>
internal sealed class ActingSystem(Action<long> act) : ISystem
{
    public void Run(in SystemContext context) => act(context.Tick);
}
