// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace IdleGame.Soak.Tests;

/// <summary>
/// A test-only module that plants a broken rule in one seed's world: its system writes the world's seed into
/// a table store of its own, and its rule is broken on a named tick of the world of a named seed alone. A
/// soak handed it meets a world that breaks a rule in the middle of a range whose other seeds play clean,
/// which is what a run of the real soak would meet if a million ticks found a fault in one world and not the
/// next. No file of the game or the engine names it: a soak is handed it as a module of its own.
/// </summary>
/// <param name="breaksOnSeed">The seed whose world breaks the rule.</param>
/// <param name="breaksAtTick">The tick of that world the rule is broken on.</param>
internal sealed class BreaksOnOneSeedModule(ulong breaksOnSeed, long breaksAtTick) : IModule
{
    /// <summary>The ID of the rule this module states, which a report has to name.</summary>
    public const string RuleId = "soakprobe:this-seed-is-allowed";

    /// <summary>What the rule says when it is broken, which a report has to carry.</summary>
    public const string RuleBroken = "this seed's world was planted with a broken rule";

    private const string Named = "soakprobe:mod";
    private const string StoreId = "soakprobe:seed";
    private const string SystemId = "soakprobe:remember";
    private const int SeedColumn = 0;

    public NamespacedId Id { get; } = new(Named);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var seed = builder.AddTableStore(new NamespacedId(StoreId), rowCount: 1, typeof(long));
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId(SystemId), SystemPhase.Update, new Remember(seed))
            {
                Writes = [new NamespacedId(StoreId)],
            });
        builder.AddInvariant(
            new InvariantDeclaration(new NamespacedId(RuleId), new SeedIsAllowed(seed, breaksOnSeed, breaksAtTick))
            {
                Reads = [new NamespacedId(StoreId)],
            });
    }

    // The rule over the module's own store: this is not the seed and tick the test planted a break on.
    private sealed class SeedIsAllowed(TableStore store, ulong breaksOnSeed, long breaksAtTick) : IInvariant
    {
        public void Check(in InvariantContext context)
        {
            if ((ulong)store.Read<long>(SeedColumn)[0] == breaksOnSeed && context.Tick == breaksAtTick)
            {
                context.Fail(RuleBroken);
            }
        }
    }

    private sealed class Remember(TableStore store) : ISystem
    {
        public void Run(in SystemContext context) => store.Write<long>(SeedColumn)[0] = (long)context.Seed.Value;
    }
}
