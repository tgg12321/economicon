// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module with two tunables of its own, one of each type, a tally store and a system that adds the whole
/// tunable's value to the tally every tick: what a tunable is for, and what proves a value set for a tick is
/// what the systems of that tick read. Its ID sorts before the claim module's and its tunables' IDs sort
/// after that module's, so the two together tell the rows' ID order from the registration order.
/// </summary>
internal sealed class TunablesModule(bool withASystem = true) : IModule
{
    internal const string Rate = "b:rate";
    internal const string Share = "b:share";
    internal const string Tally = "b:tally";
    internal const string TallyingSystem = "b:tallying";

    internal const long LowestRate = 0;
    internal const long HighestRate = 10;
    internal const long DefaultRate = 2;

    /// <summary>The tally store's one column, and its one row.</summary>
    internal const int Column = 0;

    public NamespacedId Id { get; } = new("a:tunables");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The whole-number tunable made for the world built last, for a test that reads it itself.</summary>
    internal Tunable<long>? RateOfTheWorld { get; private set; }

    /// <summary>The Fixed64 tunable made for the world built last.</summary>
    internal Tunable<Fixed64>? ShareOfTheWorld { get; private set; }

    /// <summary>The tally store made for the world built last.</summary>
    internal TableStore? TallyOfTheWorld { get; private set; }

    public void Register(ModuleBuilder builder)
    {
        var rate = builder.AddTunable(new NamespacedId(Rate), LowestRate, HighestRate, DefaultRate);
        var share = builder.AddTunable(new NamespacedId(Share), Fixed64.Zero, Fixed64.One, Fixed64.One);
        RateOfTheWorld = rate;
        ShareOfTheWorld = share;

        if (!withASystem)
        {
            return;
        }

        var tally = builder.AddTableStore(new NamespacedId(Tally), rowCount: 1, typeof(long));
        TallyOfTheWorld = tally;
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId(TallyingSystem), SystemPhase.Update, new Tallying(rate, tally))
            {
                Reads = [new NamespacedId(Tunables.Store)],
                Writes = [new NamespacedId(Tally)],
            });
    }

    // Adds what the rate is set to in this tick to the tally, so the tally reads as the rates the ticks ran
    // with.
    private sealed class Tallying(Tunable<long> rate, TableStore tally) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var rows = tally.Write<long>(Column);
            rows[0] = checked(rows[0] + rate.Value);
        }
    }
}
