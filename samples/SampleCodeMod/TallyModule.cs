// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace SampleCodeMod;

/// <summary>
/// Everything this mod adds to a run, under an ID inside the pack's own: the loader refuses a module whose ID
/// is outside it, so a mod can never register under another pack's name.
/// </summary>
public sealed class TallyModule : IModule
{
    /// <summary>The store's first column: what the mod has tallied for that part so far.</summary>
    public const int TalliedColumn = 0;

    /// <summary>Its second: what one tick adds to that part, as the part's own def wrote it.</summary>
    public const int StepColumn = 1;

    /// <summary>The ID of the mod's own def type, as its def file names it.</summary>
    public static NamespacedId PartType { get; } = new("sample.code:part");

    /// <summary>The ID of the mod's store, which is what a query of its state names it by.</summary>
    public static NamespacedId Tallies { get; } = new("sample.code:tallies");

    /// <summary>The ID of the system that writes that store, once every tick.</summary>
    public static NamespacedId Tallying { get; } = new("sample.code:tallying");

    /// <summary>
    /// The ID the mod's tally is published under, which is what a screen of the mod subscribes to: both
    /// columns of the store, copied at every tick boundary. A screen reads the copy it is handed and never
    /// the store itself (design section 4.2), so this ID is the whole of what the mod's drawing half knows
    /// about its simulation half.
    /// </summary>
    public static NamespacedId TalliesPublished { get; } = new("sample.code:tallies-published");

    /// <summary>The ID of the module itself, inside the pack's own ID.</summary>
    public NamespacedId Id { get; } = new("sample.code:tally");

    /// <summary>The mod's own version, which is not the engine's: a pack versions itself.</summary>
    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>The tally needs nothing else of a world: it is the mod's own state alone.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    // The parts this mod tallies, one row of the store each, in the order a reader of the store counts them.
    // A store's rows are fixed when the world is built, so the module names the defs it was written for
    // rather than taking however many a load happens to hold.
    private static IReadOnlyList<NamespacedId> Parts =>
        [new("sample.code:part-001"), new("sample.code:part-002")];

    /// <summary>
    /// Declares the kind of content this mod brings, through the one public call the engine's own def types
    /// and every other mod's go through.
    /// </summary>
    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<PartDef>(PartType, TallyDefs.Default);
    }

    /// <summary>
    /// Registers the tally for the world being built, which makes and owns it, fills each row from its own
    /// part's def, and adds the system that writes it as a system of <c>Update</c>.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var tallies = builder.AddTableStore(Tallies, Parts.Count, typeof(long), typeof(long));
        FillTheRows(builder.Defs, tallies);
        builder.AddSystem(new SystemDeclaration(Tallying, SystemPhase.Update, new Tally(tallies))
        {
            Reads = [Tallies],
            Writes = [Tallies],
        });

        // The tally as a screen reads it: both columns, in the order a screen shows them. No previous
        // values, because a tally is a count and a frame between two ticks has nothing to blend along.
        builder.AddPublication(new PublicationDeclaration(
            TalliesPublished,
            new PublishedColumn(Tallies, TalliedColumn),
            new PublishedColumn(Tallies, StepColumn))
        {
            Reads = [Tallies],
        });
    }

    // What each part's def says its row starts at and grows by, read once while the world is built, so no
    // tick asks the database anything. A part no pack of the load declares keeps the zeros the store was made
    // with, and its row never grows: a world built from no content at all still holds the store.
    private static void FillTheRows(DefDatabase defs, TableStore tallies)
    {
        var tallied = tallies.Write<long>(TalliedColumn);
        var step = tallies.Write<long>(StepColumn);
        for (var row = 0; row < Parts.Count; row++)
        {
            if (defs.TryGetSlot(Parts[row], out var slot))
            {
                var part = defs.Get<PartDef>(slot);
                tallied[row] = part.Start;
                step[row] = part.Step;
            }
        }
    }

    // Every row's own step onto its own tally, every tick, so whoever reads the store sees each part grow at
    // its def's pace. The column is written in place, through the span the store hands out, so a tick
    // allocates nothing.
    private sealed class Tally(TableStore tallies) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var tallied = tallies.Write<long>(TalliedColumn);
            var step = tallies.Read<long>(StepColumn);
            for (var row = 0; row < tallied.Length; row++)
            {
                tallied[row] = checked(tallied[row] + step[row]);
            }
        }
    }
}
