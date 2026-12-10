// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace TestMod;

/// <summary>
/// How the stand-in mod's inspection joins a world: a module of its own pack that registers a table store of
/// one row for the inspection's tally and adds the inspection as a system that declares and writes it. The
/// world hashes the store into its trail like any other, so what the mod computed on the scheduler is part
/// of what two runs of the world are compared by.
/// </summary>
/// <param name="widgets">How many widgets the inspection looks at each tick.</param>
public sealed class InspectionModule(int widgets) : IModule
{
    /// <summary>The store's one column: the tally the latest tick's inspection left.</summary>
    public const int TallyColumn = 0;

    /// <summary>The ID of the mod's table store, which is what the world's hash trail lists it under.</summary>
    public static NamespacedId Tally { get; } = new("testmod:tally");

    /// <summary>
    /// The ID of the system that inspects, in the mod's own pack: the ID that keys its benches' streams, so
    /// a draw of this system is a draw no engine system makes.
    /// </summary>
    public static NamespacedId System { get; } = new("testmod:inspection");

    public NamespacedId Id { get; } = new("testmod:inspecting");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// Registers the tally for the world being built, which makes and owns it, and adds the inspection over
    /// it as a system of <c>Update</c>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The module was made for an inspection of no widgets. The world's load fails with it, naming the module.
    /// </exception>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var tally = builder.AddTableStore(Tally, rowCount: 1, typeof(long));
        builder.AddSystem(new SystemDeclaration(System, SystemPhase.Update, new WidgetInspection(widgets, tally))
        {
            Writes = [Tally],
        });
    }
}
