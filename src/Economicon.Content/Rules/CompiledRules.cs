// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// Every rule the defs of one load carry, compiled and held with the loaded content: formulas and conditions,
/// modifiers and effects, each in the order its def and field were read. Nothing here changes once the load
/// is done, so a world may evaluate any of them from many threads at once.
/// </summary>
public sealed class CompiledRules
{
    internal CompiledRules(
        ImmutableArray<DefRule> rules,
        ImmutableArray<DefModifier> modifiers,
        ImmutableArray<DefEffect> effects)
    {
        Rules = rules;
        Modifiers = modifiers;
        Effects = effects;
    }

    /// <summary>The formulas and conditions, in the order their defs and fields were read.</summary>
    public ImmutableArray<DefRule> Rules { get; }

    /// <summary>The modifiers, in the order their defs and fields were read.</summary>
    public ImmutableArray<DefModifier> Modifiers { get; }

    /// <summary>The effects, in the order their defs and fields were read.</summary>
    public ImmutableArray<DefEffect> Effects { get; }

    /// <summary>How many rules the load compiled, of all three kinds.</summary>
    public int Count => Rules.Length + Modifiers.Length + Effects.Length;

    /// <summary>No rules at all: the defs carried none, or a stage found a fault.</summary>
    internal static CompiledRules None() => new([], [], []);
}
