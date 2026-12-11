// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// Puts tons on the cart a command names and publishes what it did: the action whose input names one of the
/// world's entities, and whose apply step reaches that entity's values.
/// </summary>
internal sealed class LoadingAction(Component<long> tons, WorldEvent<CartLoaded> loaded) : IAction<Carting>
{
    /// <summary>Why the action refuses a load of nothing.</summary>
    internal const string TonsNotPositive = "a:tons-not-positive";

    // Read once, as a module reads every ID it names: a rejection on the tick path builds no text.
    private readonly ActionVerdict _notPositive =
        ActionVerdict.RejectedBecause(new NamespacedId(TonsNotPositive));

    public ActionVerdict Validate(in SystemContext context, in Carting input) =>
        input.Tons > 0 ? ActionVerdict.Accepted : _notPositive;

    public void Apply(in SystemContext context, in Carting input)
    {
        tons.Write(input.Cart) += input.Tons;
        loaded.Publish(in context, new CartLoaded(input.Cart, input.Tons));
    }
}
