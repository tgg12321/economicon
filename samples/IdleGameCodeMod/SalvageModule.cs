// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;

namespace IdleGameCodeMod;

/// <summary>
/// What this mod adds to a world of the idle game: a salvage yard with a heap of scrap in it, the tick's work
/// that fills the heap, the one order a player may give it, and the console command that answers for it. It
/// registers after the game's own module,
/// because what it adds builds on the goods, workshops and coins that module brings.
/// </summary>
public sealed class SalvageModule : IModule
{
    /// <summary>The idle game's own module, which brings the world this mod adds to.</summary>
    public static NamespacedId TheGamesModule => new("idle:game");

    /// <summary>The mod's store: the salvage yard, which is one heap and so one row.</summary>
    public static NamespacedId Heap => new("idle.code:heap");

    /// <summary>The column of <see cref="Heap"/> holding how much scrap is on the heap right now.</summary>
    public const int ScrapInTheHeap = 0;

    /// <summary>The column of <see cref="Heap"/> tallying how much scrap the run has taken off it.</summary>
    public const int ScrapTakenOut = 1;

    /// <summary>The one row of <see cref="Heap"/>, there being one yard in a town.</summary>
    public const int TheHeap = 0;

    /// <summary>
    /// How much scrap the town throws on the heap each tick. A hundred thousand ticks of a run leave it
    /// hundreds of thousands of units deep, far inside what a whole count holds, so no run overflows it.
    /// </summary>
    public const long ScrapEachTick = 3;

    /// <summary>
    /// The heap as the mod's own screen reads it: how much scrap is on it and how much the run has taken
    /// off it, copied at every tick boundary. The mod's presentation side subscribes to this ID
    /// (<c>IdleGameCodeMod.Screens</c>), exactly as the game's own reader subscribes to the game's.
    /// </summary>
    public static NamespacedId TheHeapPublished => new("idle.code:the-heap");

    /// <summary>The tick's work in the yard.</summary>
    public static NamespacedId Salvaging => new("idle.code:salvaging");

    /// <summary>The order a player gives the yard: take this much scrap off the heap.</summary>
    public static NamespacedId TakeScrap => new("idle.code:take-scrap");

    /// <summary>Why an order is refused: the heap has not got the scrap it asks for.</summary>
    public static NamespacedId NotInTheHeap => new("idle.code:not-in-the-heap");

    /// <summary>How many rows the yard's store holds: the one heap.</summary>
    private const int OneHeap = 1;

    public NamespacedId Id { get; } = new("idle.code:salvage");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn { get; } = [TheGamesModule];

    /// <summary>
    /// Adds the yard's heap, the system that fills it every tick, the order that empties it, and the console
    /// command that answers for the yard. All through the same module API the game's own code uses: nothing
    /// here is a shortcut a mod alone has.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var heap = builder.AddTableStore(Heap, OneHeap, typeof(long), typeof(long));
        builder.AddSystem(
            new SystemDeclaration(Salvaging, SystemPhase.Update, new SalvagingSystem(heap))
            {
                Writes = [Heap],
            });
        var taking = builder.AddAction(
            new ActionDeclaration<Haul>(TakeScrap, new TakeScrapAction(heap))
            {
                Reads = [Heap],
                Writes = [Heap],
            });
        builder.AddCommandType(TakeScrap, taking, Haul.Read);

        // The heap as a screen reads it: both counts, in the order a screen shows them, declared as a read
        // of the mod's own store. No previous values: a count of units does not move between ticks for a
        // frame to blend along.
        builder.AddPublication(new PublicationDeclaration(
            TheHeapPublished,
            new PublishedColumn(Heap, ScrapInTheHeap),
            new PublishedColumn(Heap, ScrapTakenOut))
        {
            Reads = [Heap],
        });
        builder.AddConsoleCommand(
            YardReport.Yard,
            YardReport.Means,
            (in ControlRequest request, Utf8JsonWriter answer) => YardReport.Of(heap, request, answer),
            YardReport.Units);
    }
}
