// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module that registers one publication and nothing else, over the columns and with the declared reads a
/// test names: how a test registers a publication of another module's store, or one that names what it must
/// not.
/// </summary>
internal sealed class ViewingModule(
    string id,
    NamespacedId publication,
    PublishedColumn[] columns,
    NamespacedId[] reads,
    bool previousValues = false) : IModule
{
    public NamespacedId Id { get; } = new(id);

    /// <summary>
    /// The entity components the publication copies instead of store columns, for a test of publishing
    /// entities; none unless a test names them.
    /// </summary>
    internal IReadOnlyList<NamespacedId> Components { get; init; } = [];

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>A module whose publication copies every column of the places store and declares that read.</summary>
    internal static ViewingModule Of(string id, NamespacedId publication, bool previousValues = false) =>
        new(
            id,
            publication,
            [
                new PublishedColumn(PlacesModule.Towns, PlacesModule.EastColumn),
                new PublishedColumn(PlacesModule.Towns, PlacesModule.NorthColumn),
                new PublishedColumn(PlacesModule.Towns, PlacesModule.PeopleColumn),
            ],
            [PlacesModule.Towns],
            previousValues);

    public void Register(ModuleBuilder builder) =>
        builder.AddPublication(
            new PublicationDeclaration(publication, columns)
            {
                Components = this.Components,
                Reads = reads,
                PreviousValues = previousValues,
            });
}
