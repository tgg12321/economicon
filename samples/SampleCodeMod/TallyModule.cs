// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace SampleCodeMod;

/// <summary>
/// Everything this mod adds to a run, under an ID inside the pack's own: the loader refuses a module whose ID
/// is outside it, so a mod can never register under another pack's name.
/// </summary>
public sealed class TallyModule : IModule
{
    /// <summary>The store's one column: what the mod has tallied so far.</summary>
    public const int TalliedColumn = 0;

    // What one tick adds to a tally. The number means nothing on its own - this mod's content is synthetic -
    // but it is the mod's own, so a store growing by it is a store this mod's system wrote.
    private const long TalliedPerTick = 3;

    /// <summary>The ID of the mod's store, which is what a query of its state names it by.</summary>
    public static NamespacedId Tallies { get; } = new("sample.code:tallies");

    /// <summary>The ID of the system that writes that store, once every tick.</summary>
    public static NamespacedId Tallying { get; } = new("sample.code:tallying");

    /// <summary>The ID of the module itself, inside the pack's own ID.</summary>
    public NamespacedId Id { get; } = new("sample.code:tally");

    /// <summary>The mod's own version, which is not the engine's: a pack versions itself.</summary>
    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>The tally needs nothing else of a world: it is the mod's own state alone.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// Registers the tally for the world being built, which makes and owns it, and adds the system that
    /// writes it as a system of <c>Update</c>.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var tallies = builder.AddTableStore(Tallies, rowCount: 1, typeof(long));
        builder.AddSystem(new SystemDeclaration(Tallying, SystemPhase.Update, new Tally(tallies))
        {
            Writes = [Tallies],
        });
    }

    // One step onto every row, every tick, so whoever reads the store sees it grow from tick to tick. The
    // column is written in place, through the span the store hands out, so a tick allocates nothing.
    private sealed class Tally(TableStore tallies) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var tallied = tallies.Write<long>(TalliedColumn);
            for (var row = 0; row < tallied.Length; row++)
            {
                tallied[row] = checked(tallied[row] + TalliedPerTick);
            }
        }
    }
}
