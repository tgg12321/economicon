// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim.Tests;

/// <summary>
/// Takes the cart a command names out of the world and puts a new one with the named tons in its place: the
/// action that spawns and removes through the world's command buffer, whether the engine's command step or a
/// system of the world ran it. Whether the cart it names is alive is the engine's check, not the action's.
/// </summary>
internal sealed class ReplacingAction(Component<long> tons, Archetype cart) : IAction<Carting>
{
    public ActionVerdict Validate(in SystemContext context, in Carting input) => ActionVerdict.Accepted;

    public void Apply(in SystemContext context, in Carting input)
    {
        context.Remove(input.Cart);
        context.Spawn(cart).Set(tons, input.Tons);
    }
}
