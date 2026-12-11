// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A test-only module whose world is told apart by its seed: its one system writes the world's seed into a
/// table store of its own, so a claim on that store holds for one seed and fails for every other and no two
/// worlds of a sweep share a state hash. Built with a seed to break on, its system throws on the second
/// tick of the world of that seed alone, which is how a sweep meets an engine error in one world and a
/// failed claim in another. Built with a seed to break its rule on, it states a rule over that store which
/// the world of that seed breaks, so a sweep meets a broken rule in one world and an engine error in
/// another. No engine file names it: a test hands it in through the catalog.
/// </summary>
/// <param name="breaksOnSeed">The seed whose world throws, or null where no world does.</param>
/// <param name="breaksTheRuleOnSeed">The seed whose world breaks the rule, or null where no world does.</param>
internal sealed class SeedWorldModule(long? breaksOnSeed = null, long? breaksTheRuleOnSeed = null) : IModule
{
    public const string Named = "seedmod:mod";

    /// <summary>The ID of the module's table store, whose one row holds the world's own seed.</summary>
    public const string Seed = "seedmod:seed";

    public const string SystemId = "seedmod:remember";

    /// <summary>The ID of the module's rule: the world's seed is not the one it was told to break on.</summary>
    public const string RuleId = "seedmod:seed-is-allowed";

    /// <summary>What the rule says when it is broken, which the report has to carry.</summary>
    public const string RuleBroken = "this world's seed was told to break the rule";

    /// <summary>What the system of the world it breaks on throws, which the report has to name.</summary>
    public const string Said = "this world was told to break";

    /// <summary>The tick the world it breaks on throws on: not the first, so the run has a tick behind it.</summary>
    public const int BreaksAtTick = 1;

    private const int SeedColumn = 0;

    public NamespacedId Id { get; } = new(Named);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var seed = builder.AddTableStore(new NamespacedId(Seed), rowCount: 1, typeof(long));
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId(SystemId), SystemPhase.Update, new Remember(seed, breaksOnSeed))
            {
                Writes = [new NamespacedId(Seed)],
            });

        builder.AddInvariant(new InvariantDeclaration(new NamespacedId(RuleId), new SeedIsAllowed(seed, breaksTheRuleOnSeed))
        {
            Reads = [new NamespacedId(Seed)],
        });
    }

    // The rule over the module's own store: the seed the system wrote is not the one the test said breaks it.
    private sealed class SeedIsAllowed(TableStore store, long? breaksTheRuleOnSeed) : IInvariant
    {
        public void Check(in InvariantContext context)
        {
            if (breaksTheRuleOnSeed is { } forbidden && store.Read<long>(SeedColumn)[0] == forbidden)
            {
                context.Fail(RuleBroken);
            }
        }
    }

    private sealed class Remember(TableStore store, long? breaksOnSeed) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var seed = (long)context.Seed.Value;
            store.Write<long>(SeedColumn)[0] = seed;
            if (seed == breaksOnSeed && context.Tick == BreaksAtTick)
            {
                throw new InvalidOperationException(Said);
            }
        }
    }
}
