// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Every rule the defs of one load carry, compiled and held with the loaded content: formulas and conditions,
/// modifiers and effects, each in the order its def and field were read. Nothing here changes once the load
/// is done, so a world may evaluate any of them from many threads at once.
/// </summary>
public sealed class CompiledRules
{
    // A rule's slot by the def and the field it was written on: what a system asks for once, when its module
    // registers, so no tick looks a rule up. Never enumerated, so what a dictionary's order depends on
    // cannot reach any result (the determinism rule).
    private readonly Dictionary<(NamespacedId Def, string Field), CompiledRule> _byDefAndField;

    // The modifiers of each value any of them changes, grouped and ordered once at load: what a system asks
    // for when its module registers, so no tick groups or orders anything. Never enumerated either.
    private readonly Dictionary<string, ValueModifiers> _byValue;

    // The effects on each value any of them changes, grouped and ordered the same way, and never enumerated.
    private readonly Dictionary<string, ValueEffects> _byTarget;

    internal CompiledRules(
        ImmutableArray<DefRule> rules,
        ImmutableArray<DefModifier> modifiers,
        ImmutableArray<DefEffect> effects,
        RuleValueCatalogue values)
    {
        Rules = rules;
        Modifiers = modifiers;
        Effects = effects;
        Values = values;
        _byDefAndField = new Dictionary<(NamespacedId, string), CompiledRule>(rules.Length);
        foreach (var rule in rules)
        {
            _byDefAndField[(rule.Def, rule.Field)] = rule.Rule;
        }

        _byValue = ValueModifiers.ByValue(modifiers);
        _byTarget = ValueEffects.ByTarget(effects);
    }

    /// <summary>The formulas and conditions, in the order their defs and fields were read.</summary>
    public ImmutableArray<DefRule> Rules { get; }

    /// <summary>The modifiers, in the order their defs and fields were read.</summary>
    public ImmutableArray<DefModifier> Modifiers { get; }

    /// <summary>The effects, in the order their defs and fields were read.</summary>
    public ImmutableArray<DefEffect> Effects { get; }

    /// <summary>
    /// The values these rules were compiled against, as the modules of the game registered them: what
    /// <see cref="CompiledRule.ValueNumbers"/> are the places in, so nothing can read a rule's values
    /// against another catalogue than the one it was checked against.
    /// </summary>
    public RuleValueCatalogue Values { get; }

    /// <summary>How many rules the load compiled, of all three kinds.</summary>
    public int Count => Rules.Length + Modifiers.Length + Effects.Length;

    /// <summary>No rules at all, against no registered values: what a world built from no content carries.</summary>
    public static CompiledRules None() => None(new RuleValueCatalogue([]));

    /// <summary>
    /// No rules at all, against the values <paramref name="values"/> registered: what a world built from no
    /// content carries when its modules still bind rule values, and what a load that found a fault carries.
    /// </summary>
    public static CompiledRules None(RuleValueCatalogue values) => new([], [], [], values);

    /// <summary>
    /// The formula or condition written on <paramref name="field"/> of the def called <paramref name="def"/>,
    /// which a system asks for when its module registers and keeps for as long as the world lives.
    /// </summary>
    /// <param name="def">The ID of the def the rule was written on.</param>
    /// <param name="field">The field it was written on, as <see cref="DefRule.Field"/> names it.</param>
    /// <param name="rule">The compiled rule, or none when this load has no rule on that field.</param>
    public bool TryFind(NamespacedId def, string field, [NotNullWhen(true)] out CompiledRule? rule) =>
        _byDefAndField.TryGetValue((def, field), out rule);

    /// <summary>
    /// The modifiers the load carries for the registered value called <paramref name="value"/>, in the order
    /// combining takes them, which a system asks for when its module registers and keeps for as long as the
    /// world lives. A value nothing modifies has none.
    /// </summary>
    /// <param name="value">The value's name, as <see cref="RuleValue.Name"/> writes it.</param>
    /// <exception cref="ArgumentOutOfRangeException">No value of that name is registered.</exception>
    public ValueModifiers ModifiersOf(string value)
    {
        if (_byValue.TryGetValue(value, out var modifiers))
        {
            return modifiers;
        }

        return ValueModifiers.None(Registered(value));
    }

    /// <summary>
    /// The effects the load carries on the registered value called <paramref name="value"/>, in the order
    /// applying takes them, which a system asks for when its module registers and keeps for as long as the
    /// world lives. A value nothing changes has none.
    /// </summary>
    /// <param name="value">The value's name, as <see cref="RuleValue.Name"/> writes it.</param>
    /// <exception cref="ArgumentOutOfRangeException">No value of that name is registered.</exception>
    public ValueEffects EffectsOn(string value)
    {
        if (_byTarget.TryGetValue(value, out var effects))
        {
            return effects;
        }

        return ValueEffects.None(Registered(value));
    }

    /// <summary>The registered value of that name, which a value with no modifier and no effect still has.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No value of that name is registered.</exception>
    private RuleValue Registered(string value)
    {
        if (!Values.TryFind(value, out var registered))
        {
            throw new ArgumentOutOfRangeException(
                nameof(value), value, "No value of that name is registered with the rules of this load.");
        }

        return registered;
    }
}
