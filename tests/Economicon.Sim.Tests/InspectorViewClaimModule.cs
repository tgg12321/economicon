// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A second module with one inspector view, whose ID sorts before the shelving module's views and whose own
/// module ID sorts after it: it registers second and is listed first. A test hands it another module's view
/// ID to have two modules claim one view.
/// </summary>
/// <param name="claimed">The ID of its view.</param>
internal sealed class InspectorViewClaimModule(string claimed = InspectorViewClaimModule.Claimed) : IModule
{
    internal const string Claimed = "a:claimed";

    internal const string ClaimedTitle = "What the claim desk holds";

    public NamespacedId Id { get; } = new("z:claiming");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddInspectorView(new NamespacedId(claimed), ClaimedTitle, static into => into.Add("claims", "3"));
    }
}
