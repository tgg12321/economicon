// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A module that brings one rule value and nothing else: what a game's or a mod's module does to let the
/// rules of its packs name a value of the world.
/// </summary>
internal sealed class DemandModule : IModule
{
    /// <summary>The value this module registers, which a rule may read and multiply.</summary>
    internal const string Rate = "demand.rate";

    public NamespacedId Id { get; } = new("demand:values");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void RegisterRuleValues(RuleValueRegistry values) =>
        values.Add(new RuleValue(Rate, RuleValueType.Fixed64) { Readable = true, AcceptsMultiply = true });

    public void Register(ModuleBuilder builder)
    {
    }
}
