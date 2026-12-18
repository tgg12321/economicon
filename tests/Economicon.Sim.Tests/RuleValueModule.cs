// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module that registers rule values and keeps the registry it was handed: what a test needs to show that
/// the registry takes nothing once the module pass is over.
/// </summary>
internal sealed class RuleValueModule : IModule
{
    /// <summary>The Fixed64 value this module registers, which a rule may read, add to and multiply.</summary>
    internal const string Rate = "a.rate";

    /// <summary>The whole-number value this module registers, which a rule may read and write.</summary>
    internal const string Stock = "a.stock";

    private readonly string _prefix;

    internal RuleValueModule(string id = "a:values", string prefix = "")
    {
        Id = new NamespacedId(id);
        _prefix = prefix;
    }

    public NamespacedId Id { get; }

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The registry the last <see cref="RegisterRuleValues"/> call was handed.</summary>
    internal RuleValueRegistry? Registry { get; private set; }

    public void RegisterRuleValues(RuleValueRegistry values)
    {
        Registry = values;
        values.Add(
            new RuleValue(_prefix + Rate, RuleValueType.Fixed64)
            {
                Readable = true,
                AcceptsAdd = true,
                AcceptsMultiply = true,
            });
        values.Add(new RuleValue(_prefix + Stock, RuleValueType.Whole) { Readable = true, Writable = true });
    }

    public void Register(ModuleBuilder builder)
    {
    }
}
