// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The module the <c>engine:modifier-load</c> scenario gets its registered values and its def type from, so
/// that pack's modifiers are checked and compiled through the one path a game's and a mod's content takes
/// (<see cref="ModuleRuleValues.Of"/> and <see cref="ModuleDefTypes.Of"/>). It registers the value the
/// modifiers change and the values their amounts read, all named in <see cref="ModifierLoadPack"/>.
/// </summary>
public sealed class ModifierLoadModule : IModule
{
    /// <inheritdoc />
    public NamespacedId Id { get; } = new($"{ModifierLoadPack.PackId}:values");

    /// <inheritdoc />
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>How many values a load of this module registers, a column of the scenario's table each.</summary>
    public static int Values => ModifierLoadPack.Amounts.Length + 1;

    /// <summary>The module brings values and a def type and nothing else: no load of it builds a world.</summary>
    public void Register(ModuleBuilder builder)
    {
    }

    /// <inheritdoc />
    public void RegisterRuleValues(RuleValueRegistry values)
    {
        ArgumentNullException.ThrowIfNull(values);

        // The one value a modifier may name, and the only one that takes modifiers at all.
        values.Add(new RuleValue(ModifierLoadPack.Rate, RuleValueType.Fixed64)
        {
            Readable = true,
            AcceptsAdd = true,
            AcceptsMultiply = true,
        });
        foreach (var amount in ModifierLoadPack.Amounts)
        {
            values.Add(new RuleValue(amount, RuleValueType.Fixed64) { Readable = true });
        }
    }

    /// <inheritdoc />
    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<ModifierLoadDef>(ModifierLoadPack.TypeId, ModifierLoadDefs.Default);
    }
}
