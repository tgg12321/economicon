// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A module that brings one rule value and the column of world state it stands for: what a game's or a mod's
/// module does to let the rules of its packs name a value of the world. A value a rule names has to be bound
/// to a column, or the world the run builds refuses it, so the store comes with the value.
/// </summary>
internal sealed class DemandModule : IModule
{
    /// <summary>The value this module registers, which a rule may read and multiply.</summary>
    internal const string Rate = "demand.rate";

    /// <summary>The rows the value is read from, one for each of a handful of wares.</summary>
    internal const int Rows = 4;

    private static readonly NamespacedId StoreId = new("demand:rates");

    public NamespacedId Id { get; } = new("demand:values");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void RegisterRuleValues(RuleValueRegistry values) =>
        values.Add(new RuleValue(Rate, RuleValueType.Fixed64) { Readable = true, AcceptsMultiply = true });

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.BindRuleValue(Rate, builder.AddTableStore(StoreId, Rows, typeof(Fixed64)), column: 0);
    }
}
