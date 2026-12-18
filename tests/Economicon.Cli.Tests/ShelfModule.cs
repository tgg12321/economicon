// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// A test-only module that puts on a shelf what the database its builder handed it holds: how many defs there
/// are, what one named thing's def says it counts, and what the thing a pack loaded after that one patches
/// says it counts. A scenario that names the packs those defs come from can then claim the numbers, and the
/// same scenario naming no pack claims the zeroes a world with no content holds. No engine file names it: a
/// test hands it in through the catalog, as a mod's is handed in.
/// </summary>
internal sealed class ShelfModule : IModule
{
    public const string Named = "shelf:mod";

    /// <summary>The module's table store: one row, the two numbers its system reads out of the database.</summary>
    public const string Stock = "shelf:stock";

    /// <summary>The column holding how many defs the world's database holds.</summary>
    public const int DefCountColumn = 0;

    /// <summary>The column holding what <see cref="Thing"/>'s def counts, or zero where there is no such def.</summary>
    public const int ThingCountColumn = 1;

    /// <summary>
    /// The column holding what <see cref="PatchedThing"/>'s def counts: a pack loaded over the one that
    /// declared it patches that number, so a world of both packs shelves a different number here than a
    /// world of the first pack alone.
    /// </summary>
    public const int PatchedCountColumn = 2;

    /// <summary>
    /// The column holding what <see cref="Thing"/> counts in the database the world is running on this tick,
    /// read fresh every tick: a content reload swaps that database, so this number follows the reload where
    /// <see cref="ThingCountColumn"/>, resolved once at registration, keeps the number the world started on.
    /// </summary>
    public const int ReloadedCountColumn = 3;

    /// <summary>The thing whose def the system reads, as the sample base pack's own file names it.</summary>
    public static readonly NamespacedId Thing = new("sample:thing-002");

    /// <summary>The thing a later pack's patch reaches, as the pack that declared it names it.</summary>
    public static readonly NamespacedId PatchedThing = new("sample:thing-001");

    public NamespacedId Id { get; } = new(Named);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var stock = builder.AddTableStore(
            new NamespacedId(Stock), rowCount: 1, typeof(long), typeof(long), typeof(long), typeof(long));
        builder.AddSystem(
            new SystemDeclaration(
                new NamespacedId("shelf:stocking"), SystemPhase.Update, new Stocking(stock, builder.Defs))
            {
                Writes = [new NamespacedId(Stock)],
            });
    }

    private sealed class Stocking(TableStore stock, DefDatabase defs) : ISystem
    {
        // The def the module starts from, resolved while it registers, as a game's module resolves its own.
        private readonly long _counted = defs.TryGetSlot(Thing, out var slot)
            ? defs.Get<ThingDef>(slot).Count
            : 0L;

        private readonly long _patched = defs.TryGetSlot(PatchedThing, out var slot)
            ? defs.Get<ThingDef>(slot).Count
            : 0L;

        public void Run(in SystemContext context)
        {
            stock.Write<long>(DefCountColumn)[0] = defs.Count;
            stock.Write<long>(ThingCountColumn)[0] = _counted;
            stock.Write<long>(PatchedCountColumn)[0] = _patched;
            stock.Write<long>(ReloadedCountColumn)[0] = context.Defs.TryGetSlot(Thing, out var slot)
                ? context.Defs.Get<ThingDef>(slot).Count
                : 0L;
        }
    }
}
