// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Economicon.Sim.Tests;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A module whose state is decimal: a table store of a wide and a narrow decimal column, and a component of
/// each width on one archetype. A world of it holds the values nothing may normalise (both zeros, both
/// infinities, a NaN with a payload, a subnormal), so a snapshot of it shows whether the save path keeps a
/// decimal value's bits (work/m2-tier-a-stores/goal.md, "Saved and hashed as they lie"). The store's version
/// and the step that brings a store saved at version 1 up to it are the test's to choose, so a world of this
/// module stands for the same module in a later build.
/// </summary>
internal sealed class DriftModule : IModule
{
    /// <summary>The wide and the narrow column of the module's table store.</summary>
    internal const int WideColumn = 0;
    internal const int NarrowColumn = 1;

    internal static readonly NamespacedId DriftId = new("a:drift");
    internal static readonly NamespacedId RateId = new("a:rate");
    internal static readonly NamespacedId NarrowRateId = new("a:narrow-rate");
    internal static readonly NamespacedId DriftingId = new("a:drifting");

    private readonly int _version;
    private readonly StoreMigration? _broughtUpFromVersion1;

    /// <summary>
    /// The module with its table store at <paramref name="version"/>, bringing a store saved at version 1 up
    /// through <paramref name="broughtUpFromVersion1"/> where one is given.
    /// </summary>
    internal DriftModule(int version = 1, StoreMigration? broughtUpFromVersion1 = null)
    {
        _version = version;
        _broughtUpFromVersion1 = broughtUpFromVersion1;
    }

    public NamespacedId Id { get; } = new("a:drift-module");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The table store of decimal columns, for the world built last.</summary>
    internal TableStore Drift { get; private set; } = null!;

    /// <summary>The wide decimal component, for the world built last.</summary>
    internal Component<double> Rate { get; private set; } = null!;

    /// <summary>The narrow decimal component, for the world built last.</summary>
    internal Component<float> NarrowRate { get; private set; } = null!;

    /// <summary>What a drifting entity is made of, for the world built last.</summary>
    internal Archetype Drifting { get; private set; } = null!;

    public void Register(ModuleBuilder builder)
    {
        Drift = builder.AddTableStore(DriftId, SpecialDecimals.Count, typeof(double), typeof(float));
        builder.VersionStore(Drift, _version);
        if (_broughtUpFromVersion1 is not null)
        {
            builder.MigrateStore(Drift, fromVersion: 1, _broughtUpFromVersion1);
        }

        Rate = builder.AddComponent<double>(RateId);
        NarrowRate = builder.AddComponent<float>(NarrowRateId);
        Drifting = builder.AddArchetype(Rate, NarrowRate);
        builder.AddSystem(new SystemDeclaration(
            DriftingId, SystemPhase.Update, new DriftingSystem(Drift, Rate, NarrowRate, Drifting))
        {
            Writes = [DriftId, RateId, NarrowRateId],
        });
    }
}
