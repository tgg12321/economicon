// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// The working space one thread needs to combine the modifiers of one value or to apply the effects on it:
/// made once by the system that runs them and reused every tick, so no tick allocates. It belongs to the
/// modifiers or the effects it was made for, and may not be shared between threads.
/// </summary>
public sealed class RuleScratch
{
    /// <summary>Makes the space the modifiers of one value need, once, outside the tick.</summary>
    /// <param name="modifiers">The modifiers this space is for; combining any others with it is refused.</param>
    public RuleScratch(ValueModifiers modifiers)
        : this(modifiers, LongestOf(modifiers))
    {
    }

    /// <summary>Makes the space the effects on one value need, once, outside the tick.</summary>
    /// <param name="effects">The effects this space is for; applying any others with it is refused.</param>
    public RuleScratch(ValueEffects effects)
        : this(effects, LongestOf(effects))
    {
    }

    private RuleScratch(object owner, int longest)
    {
        Owner = owner;
        Rule = new long[longest];
        Amounts = new long[CompiledRule.RowsPerBatch];
        RuleFailures = new int[CompiledRule.RowsPerBatch];
        Gates = new long[CompiledRule.RowsPerBatch];
        GateFailures = new int[CompiledRule.RowsPerBatch];
    }

    /// <summary>The modifiers or the effects this space was made for: running any others with it is refused.</summary>
    internal object Owner { get; }

    /// <summary>Where a modifier's or an effect's own rule evaluates.</summary>
    internal long[] Rule { get; }

    /// <summary>The amount one modifier or effect gives each row of a batch.</summary>
    internal long[] Amounts { get; }

    /// <summary>The failure of that rule on each row of a batch.</summary>
    internal int[] RuleFailures { get; }

    /// <summary>Whether one condition holds on each row of a batch: 1 where it does.</summary>
    internal long[] Gates { get; }

    /// <summary>The failure of that condition on each row of a batch.</summary>
    internal int[] GateFailures { get; }

    // One rule is evaluated at a time, a condition before the value it gates, so the longest of them all says
    // how much room they need.
    private static int LongestOf(ValueModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(modifiers);
        var longest = 0;
        foreach (var modifier in modifiers.InOrder)
        {
            longest = Longer(longest, modifier.Modifier.Value, modifier.Modifier.When);
        }

        return longest;
    }

    private static int LongestOf(ValueEffects effects)
    {
        ArgumentNullException.ThrowIfNull(effects);
        var longest = 0;
        foreach (var effect in effects.InOrder)
        {
            longest = Longer(longest, effect.Effect.Value, effect.Effect.When);
        }

        return longest;
    }

    private static int Longer(int longest, CompiledRule value, CompiledRule? when)
    {
        if (value.ScratchLength > longest)
        {
            longest = value.ScratchLength;
        }

        return when is { } gate && gate.ScratchLength > longest ? gate.ScratchLength : longest;
    }
}
