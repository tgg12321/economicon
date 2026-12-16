// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Authority;

/// <summary>
/// The engine module that runs the <c>decimal-load</c> scenario: a grid of ground heights in metres and the
/// rate one site wears down at, both decimal, and one system that erodes them each tick. Work of this kind
/// (terrain, climate) is float-heavy by nature, so it runs on one machine and reaches the others as
/// snapshots (design section 5). A host builds a world from it to see decimal state run - the shipped
/// scenario, a field image of the grid - and a mod that wants to run beside it names this module's ID.
/// </summary>
public sealed class DecimalLoadModule : IModule
{
    /// <summary>The pack every name the load brings is in: the engine's own.</summary>
    internal const string Pack = "engine";

    /// <summary>How wide and how tall the height grid is, so a field image of it shows a map.</summary>
    internal const int GridWidth = 32;

    internal const int GridHeight = 32;

    /// <summary>The one column the heights are in, and how many sites the module spawns.</summary>
    internal const int HeightColumn = 0;

    internal const int Sites = 4;

    /// <summary>The grid of ground heights, in metres, and the metres a site wears down in a tick.</summary>
    internal static readonly NamespacedId FieldId = new($"{Pack}:decimal-field");

    internal static readonly NamespacedId RateId = new($"{Pack}:decimal-rate");

    /// <summary>The system that erodes both.</summary>
    internal static readonly NamespacedId ErosionId = new($"{Pack}:decimal-step");

    /// <summary>The module's ID: what a mod names to depend on it, and what a replay of its run records.</summary>
    public NamespacedId Id { get; } = new($"{Pack}:decimal-load");

    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>Nothing: the load is the engine's own and reads no other module's parts.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// Adds the grid, the rate and the one system that writes them. The grid is registered with a shape, so
    /// <c>econ inspect</c> draws it as a field image.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var field = builder.AddTableStore(
            FieldId, GridWidth * GridHeight, new GridShape(GridWidth, GridHeight), typeof(double));
        var rate = builder.AddComponent<float>(RateId);
        var site = builder.AddArchetype(rate);
        builder.AddSystem(new SystemDeclaration(
            ErosionId, SystemPhase.Update, new ErosionSystem(field, rate, site, builder.AddQuery(rate)))
        {
            Writes = [FieldId, RateId],
        });
    }
}
