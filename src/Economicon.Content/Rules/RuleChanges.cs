// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// What two loads' compiled rules disagree on. A hot reload asks before it offers one load's database in
/// place of the other's: a world's systems take the compiled formulas, modifiers and effects they evaluate
/// once, while they register, and size their working space from them, so a load whose rules compile to
/// something else is not content a running world can be moved onto.
/// </summary>
public static class RuleChanges
{
    /// <summary>
    /// The fields the two loads do not carry the same compiled rule on, named <c>pack:name.field</c>: the
    /// fields <paramref name="candidate"/> compiles differently or carries newly, in its read order, then the
    /// fields only <paramref name="inUse"/> carries. Where a rule is written is not part of the comparison,
    /// so respacing or moving one is no change at all.
    /// </summary>
    /// <param name="inUse">The rules of the load in use.</param>
    /// <param name="candidate">The rules of the load offered in its place.</param>
    public static ImmutableArray<string> Between(CompiledRules inUse, CompiledRules candidate)
    {
        ArgumentNullException.ThrowIfNull(inUse);
        ArgumentNullException.ThrowIfNull(candidate);

        var changed = ImmutableArray.CreateBuilder<string>();
        AddChangedRules(changed, inUse, candidate);
        AddChanged(
            changed,
            inUse.Modifiers,
            candidate.Modifiers,
            static modifier => (modifier.Def, modifier.Field),
            static (before, now) => Same(before.Modifier, now.Modifier));
        AddChanged(
            changed,
            inUse.Effects,
            candidate.Effects,
            static effect => (effect.Def, effect.Field),
            static (before, now) => Same(before.Effect, now.Effect));
        return changed.DrainToImmutable();
    }

    /// <summary>
    /// The formulas and the conditions, looked up through the loads' own by-field index rather than through
    /// one built here: a load has one rule a def field, so this is the longest of the three lists and the
    /// one a reload cannot afford to copy (work/m3-hot-reload/questions.md, Q1).
    /// </summary>
    private static void AddChangedRules(
        ImmutableArray<string>.Builder changed, CompiledRules inUse, CompiledRules candidate)
    {
        foreach (var rule in candidate.Rules)
        {
            if (!inUse.TryFind(rule.Def, rule.Field, out var before) || !Same(before, rule.Rule))
            {
                changed.Add($"{rule.Def}.{rule.Field}");
            }
        }

        foreach (var rule in inUse.Rules)
        {
            if (!candidate.TryFind(rule.Def, rule.Field, out _))
            {
                changed.Add($"{rule.Def}.{rule.Field}");
            }
        }
    }

    private static void AddChanged<T>(
        ImmutableArray<string>.Builder changed,
        ImmutableArray<T> inUse,
        ImmutableArray<T> candidate,
        Func<T, (NamespacedId Def, string Field)> fieldOf,
        Func<T, T, bool> same)
    {
        var before = ByField(inUse, fieldOf);
        foreach (var carried in candidate)
        {
            var field = fieldOf(carried);
            if (!before.TryGetValue(field, out var was) || !same(was, carried))
            {
                changed.Add($"{field.Def}.{field.Field}");
            }
        }

        var now = ByField(candidate, fieldOf);
        foreach (var carried in inUse)
        {
            var field = fieldOf(carried);
            if (!now.ContainsKey(field))
            {
                changed.Add($"{field.Def}.{field.Field}");
            }
        }
    }

    /// <summary>
    /// One list by the def field each of its entries was written on, which is unique: a list field numbers
    /// its items into the field name (<c>modifiers[0]</c>). Only looked up, never enumerated, so what its
    /// order depends on reaches no result (.claude/rules/determinism.md).
    /// </summary>
    private static Dictionary<(NamespacedId Def, string Field), T> ByField<T>(
        ImmutableArray<T> carried, Func<T, (NamespacedId Def, string Field)> fieldOf)
    {
        var byField = new Dictionary<(NamespacedId Def, string Field), T>(carried.Length);
        foreach (var one in carried)
        {
            byField[fieldOf(one)] = one;
        }

        return byField;
    }

    /// <summary>
    /// Whether two compiled rules do the same work: the same steps over the same operands, the same
    /// constants, and the same places in the value catalogue. A step's position in its content file is left
    /// out, because it is what the rule says and not where it is written that a world evaluates.
    /// </summary>
    private static bool Same(CompiledRule? inUse, CompiledRule? candidate) =>
        ReferenceEquals(inUse, candidate)
        || (inUse is not null
            && candidate is not null
            && inUse.Type == candidate.Type
            && inUse.ResultSlots == candidate.ResultSlots
            && inUse.GuardSlots == candidate.GuardSlots
            && inUse.Constants.SequenceEqual(candidate.Constants)
            && inUse.ValueNumbers.SequenceEqual(candidate.ValueNumbers)
            && SameSteps(inUse.Steps, candidate.Steps));

    private static bool Same(CompiledModifier inUse, CompiledModifier candidate) =>
        inUse.Kind == candidate.Kind
        && string.Equals(inUse.Target.Name, candidate.Target.Name, StringComparison.Ordinal)
        && Same(inUse.Value, candidate.Value)
        && Same(inUse.When, candidate.When);

    private static bool Same(CompiledEffect inUse, CompiledEffect candidate) =>
        inUse.Kind == candidate.Kind
        && string.Equals(inUse.Target.Name, candidate.Target.Name, StringComparison.Ordinal)
        && Same(inUse.Value, candidate.Value)
        && Same(inUse.When, candidate.When);

    /// <summary>
    /// Step by step, and operand by operand within a step: a step is a record struct over an
    /// <see cref="ImmutableArray{T}"/>, whose own equality is the identity of the array behind it, so two
    /// separately compiled runs of the same rule never compare equal as records.
    /// </summary>
    private static bool SameSteps(ImmutableArray<RuleStep> inUse, ImmutableArray<RuleStep> candidate)
    {
        if (inUse.Length != candidate.Length)
        {
            return false;
        }

        for (var at = 0; at < inUse.Length; at++)
        {
            if (inUse[at].Operation != candidate[at].Operation
                || inUse[at].Target != candidate[at].Target
                || !inUse[at].Operands.SequenceEqual(candidate[at].Operands))
            {
                return false;
            }
        }

        return true;
    }
}
