// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A pack whose whole content is two tunables, one of each kind a tunable holds: what the tools list a
/// world's tunables out of, with no system, store or command to read them through. It registers them in the
/// reverse of the order their IDs sort in, so a listing in ID order is one the registration order did not
/// give it by chance.
/// </summary>
internal sealed class TunedPackModule : IModule
{
    /// <summary>The whole-number tunable, whose ID sorts before the rate's.</summary>
    public const string Count = "tuning:count";

    /// <summary>The rate tunable, registered first.</summary>
    public const string Rate = "tuning:rate";

    public const long FewestCounted = 1;

    public const long MostCounted = 9;

    public const long CountedByDefault = 4;

    public NamespacedId Id { get; } = new("tuning:pack");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The lowest rate the rate tunable takes.</summary>
    public static Fixed64 SlowestRate => Fixed64.Zero;

    /// <summary>The highest rate it takes, which is also what it starts at.</summary>
    public static Fixed64 FastestRate => Fixed64.One;

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddTunable(new NamespacedId(Rate), SlowestRate, FastestRate, FastestRate);
        builder.AddTunable(new NamespacedId(Count), FewestCounted, MostCounted, CountedByDefault);
    }
}
